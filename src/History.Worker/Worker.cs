
using System.Text.Json;
using History.Worker.Data;
using History.Worker.Models;
using History.Worker.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SupportChat.Contracts.Events;

namespace History.Worker;

public class Worker : BackgroundService
{
    private const string RetryCountHeader = "x-retry-count";

    private readonly ILogger<Worker> _logger;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly RabbitMqSettings _settings;

    public Worker(
        ILogger<Worker> logger,
        IServiceScopeFactory scopeFactory,
        IOptions<RabbitMqSettings> settings)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
        _settings = settings.Value;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        try
        {
            using (var scope = _scopeFactory.CreateScope())
            {
                var db = scope.ServiceProvider
                    .GetRequiredService<HistoryDbContext>();

                await db.Database.EnsureCreatedAsync(stoppingToken);
            }

            var factory = new ConnectionFactory
            {
                HostName = _settings.HostName,
                Port = _settings.Port,
                UserName = _settings.UserName,
                Password = _settings.Password,
                VirtualHost = _settings.VirtualHost,
                AutomaticRecoveryEnabled = true
            };

            await using var connection =
                await factory.CreateConnectionAsync(stoppingToken);

            var channelOptions = new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true);

            await using var channel =
                await connection.CreateChannelAsync(
                    channelOptions,
                    stoppingToken);

            // Main Exchange and Queue
            await channel.ExchangeDeclareAsync(
                _settings.Exchange,
                ExchangeType.Topic,
                durable: true,
                autoDelete: false,
                arguments: null,
                cancellationToken: stoppingToken);

            await channel.QueueDeclareAsync(
                _settings.Queue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: stoppingToken);

            await channel.QueueBindAsync(
                _settings.Queue,
                _settings.Exchange,
                _settings.RoutingKey,
                arguments: null,
                cancellationToken: stoppingToken);

            // Retry Exchange
            await channel.ExchangeDeclareAsync(
                _settings.RetryExchange,
                ExchangeType.Direct,
                durable: true,
                autoDelete: false,
                arguments: null,
                cancellationToken: stoppingToken);

            // Retry Queue with 10-second TTL
            var retryArguments = new Dictionary<string, object?>
            {
                ["x-message-ttl"] =
                    (long)_settings.RetryDelayMilliseconds,

                ["x-dead-letter-exchange"] =
                    _settings.Exchange,

                ["x-dead-letter-routing-key"] =
                    _settings.RoutingKey
            };

            await channel.QueueDeclareAsync(
                _settings.RetryQueue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: retryArguments,
                cancellationToken: stoppingToken);

            await channel.QueueBindAsync(
                _settings.RetryQueue,
                _settings.RetryExchange,
                _settings.RetryRoutingKey,
                arguments: null,
                cancellationToken: stoppingToken);

            // Dead Letter Exchange
            await channel.ExchangeDeclareAsync(
                _settings.DeadLetterExchange,
                ExchangeType.Direct,
                durable: true,
                autoDelete: false,
                arguments: null,
                cancellationToken: stoppingToken);

            // Dead Letter Queue
            await channel.QueueDeclareAsync(
                _settings.DeadLetterQueue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: stoppingToken);

            await channel.QueueBindAsync(
                _settings.DeadLetterQueue,
                _settings.DeadLetterExchange,
                _settings.DeadLetterRoutingKey,
                arguments: null,
                cancellationToken: stoppingToken);

            _logger.LogInformation(
                "RabbitMQ topology initialized. Main={MainQueue}, Retry={RetryQueue}, DLQ={DLQ}",
                _settings.Queue,
                _settings.RetryQueue,
                _settings.DeadLetterQueue);

            await channel.BasicQosAsync(
                prefetchSize: 0,
                prefetchCount: 1,
                global: false,
                cancellationToken: stoppingToken);

            var consumer = new AsyncEventingBasicConsumer(channel);

            consumer.ReceivedAsync += async (_, eventArgs) =>
            {
                var body = eventArgs.Body.ToArray();

                MessageCreatedEvent? messageEvent;

                // Deserialize event
                try
                {
                    messageEvent =
                        JsonSerializer.Deserialize<MessageCreatedEvent>(body);

                    if (messageEvent is null ||
                        messageEvent.EventId == Guid.Empty)
                    {
                        throw new JsonException(
                            "Invalid or empty MessageCreatedEvent.");
                    }
                }
                catch (JsonException ex)
                {
                    _logger.LogError(
                        ex,
                        "Invalid event. Sending message to DLQ.");

                    try
                    {
                        await PublishToDeadLetterAsync(
                            channel,
                            body,
                            0,
                            stoppingToken);

                        await channel.BasicAckAsync(
                            eventArgs.DeliveryTag,
                            false,
                            stoppingToken);
                    }
                    catch (Exception publishException)
                    {
                        _logger.LogError(
                            publishException,
                            "Could not publish invalid message to DLQ.");

                        await channel.BasicNackAsync(
                            eventArgs.DeliveryTag,
                            false,
                            true,
                            stoppingToken);
                    }

                    return;
                }

                var retryCount = GetRetryCount(
                    eventArgs.BasicProperties);

                try
                {
                    using var scope = _scopeFactory.CreateScope();

                    var db = scope.ServiceProvider
                        .GetRequiredService<HistoryDbContext>();

                    var alreadyProcessed = await db.ProcessedEvents
                        .AnyAsync(
                            x => x.EventId == messageEvent.EventId,
                            stoppingToken);

                    if (alreadyProcessed)
                    {
                        _logger.LogInformation(
                            "Duplicate event {EventId} ignored.",
                            messageEvent.EventId);

                        await channel.BasicAckAsync(
                            eventArgs.DeliveryTag,
                            false,
                            stoppingToken);

                        return;
                    }


                    // Save event to SQLite
                    var processedEvent = new ProcessedEvent
                    {
                        EventId = messageEvent.EventId,
                        MessageId = messageEvent.MessageId,
                        ConversationId = messageEvent.ConversationId,
                        SenderName = messageEvent.SenderName,
                        Content = messageEvent.Content,
                        CreatedAt = messageEvent.CreatedAt,
                        ProcessedAt = DateTime.UtcNow
                    };

                    db.ProcessedEvents.Add(processedEvent);

                    await db.SaveChangesAsync(stoppingToken);

                    await channel.BasicAckAsync(
                        eventArgs.DeliveryTag,
                        false,
                        stoppingToken);

                    _logger.LogInformation(
                        "Successfully processed event {EventId} from {SenderName}.",
                        messageEvent.EventId,
                        messageEvent.SenderName);
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Failed to process event {EventId}. Retry count: {RetryCount}.",
                        messageEvent.EventId,
                        retryCount);

                    try
                    {
                        if (retryCount < _settings.MaxRetryCount)
                        {
                            var nextRetryCount = retryCount + 1;

                            await PublishToRetryAsync(
                                channel,
                                body,
                                nextRetryCount,
                                stoppingToken);

                            _logger.LogWarning(
                                "Event {EventId} sent to Retry Queue. Attempt {Attempt}/{MaxAttempts}.",
                                messageEvent.EventId,
                                nextRetryCount,
                                _settings.MaxRetryCount);
                        }
                        else
                        {
                            await PublishToDeadLetterAsync(
                                channel,
                                body,
                                retryCount,
                                stoppingToken);

                            _logger.LogError(
                                "Event {EventId} exceeded retry limit. Sent to DLQ.",
                                messageEvent.EventId);
                        }

                        await channel.BasicAckAsync(
                            eventArgs.DeliveryTag,
                            false,
                            stoppingToken);
                    }
                    catch (Exception publishException)
                    {
                        _logger.LogError(
                            publishException,
                            "Failed to forward event {EventId}. Requeue original message.",
                            messageEvent.EventId);

                        await channel.BasicNackAsync(
                            eventArgs.DeliveryTag,
                            false,
                            true,
                            stoppingToken);
                    }
                }
            };

            await channel.BasicConsumeAsync(
                queue: _settings.Queue,
                autoAck: false,
                consumer: consumer,
                cancellationToken: stoppingToken);

            _logger.LogInformation(
                "History Worker is consuming queue {Queue}.",
                _settings.Queue);

            await Task.Delay(
                Timeout.Infinite,
                stoppingToken);
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation("History Worker is stopping.");
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "History Worker encountered an error.");

            throw;
        }
    }

    private static int GetRetryCount(
        IReadOnlyBasicProperties properties)
    {
        if (properties.Headers is null ||
            !properties.Headers.TryGetValue(
                RetryCountHeader,
                out var value) ||
            value is null)
        {
            return 0;
        }

        return Convert.ToInt32(value);
    }

    private async Task PublishToRetryAsync(
        IChannel channel,
        byte[] body,
        int retryCount,
        CancellationToken cancellationToken)
    {
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            Headers = new Dictionary<string, object?>
            {
                [RetryCountHeader] = retryCount
            }
        };

        await channel.BasicPublishAsync(
            exchange: _settings.RetryExchange,
            routingKey: _settings.RetryRoutingKey,
            mandatory: true,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }

    private async Task PublishToDeadLetterAsync(
        IChannel channel,
        byte[] body,
        int retryCount,
        CancellationToken cancellationToken)
    {
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            Headers = new Dictionary<string, object?>
            {
                [RetryCountHeader] = retryCount
            }
        };

        await channel.BasicPublishAsync(
            exchange: _settings.DeadLetterExchange,
            routingKey: _settings.DeadLetterRoutingKey,
            mandatory: true,
            basicProperties: properties,
            body: body,
            cancellationToken: cancellationToken);
    }
}
