
using System.Text.Json;
using History.Worker.Data;
using History.Worker.Models;
using History.Worker.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using SupportChat.Contracts.Events;
using SupportChat.Monitoring.Services;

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

                await db.Database.ExecuteSqlRawAsync(
                    """
                    CREATE TABLE IF NOT EXISTS ProcessedConversations
                    (
                        EventId TEXT NOT NULL PRIMARY KEY,
                        ConversationId TEXT NOT NULL,
                        ClosedAt TEXT NOT NULL,
                        ProcessedAt TEXT NOT NULL
                    );
                    """,
                    stoppingToken);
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
                var eventType = eventArgs.BasicProperties.Type;
                var retryCount = GetRetryCount(eventArgs.BasicProperties);

                Guid eventId = Guid.Empty;

                try
                {
                    if (eventType == nameof(MessageCreatedEvent))
                    {
                        var messageEvent =
                            JsonSerializer.Deserialize<MessageCreatedEvent>(body);

                        if (messageEvent is null ||
                            messageEvent.EventId == Guid.Empty ||
                            messageEvent.MessageId == Guid.Empty ||
                            messageEvent.ConversationId == Guid.Empty)
                        {
                            throw new JsonException(
                                "Invalid MessageCreatedEvent.");
                        }

                        eventId = messageEvent.EventId;

                        await ProcessMessageCreatedAsync(
                            messageEvent,
                            stoppingToken);
                    }
                    else if (eventType == nameof(ConversationClosedEvent))
                    {
                        var closedEvent =
                            JsonSerializer.Deserialize<ConversationClosedEvent>(body);

                        if (closedEvent is null ||
                            closedEvent.EventId == Guid.Empty ||
                            closedEvent.ConversationId == Guid.Empty)
                        {
                            throw new JsonException(
                                "Invalid ConversationClosedEvent.");
                        }

                        eventId = closedEvent.EventId;

                        await ProcessConversationClosedAsync(
                            closedEvent,
                            stoppingToken);
                    }
                    else
                    {
                        throw new JsonException(
                            $"Unsupported event type: {eventType ?? "(null)"}");
                    }

                    await RecordMetricSafelyAsync(
                        metrics => metrics.IncrementProcessedAsync(),
                        stoppingToken);

                    await channel.BasicAckAsync(
                        eventArgs.DeliveryTag,
                        false,
                        stoppingToken);

                    _logger.LogInformation(
                        "Successfully processed {EventType}, EventId={EventId}.",
                        eventType,
                        eventId);
                }
                catch (JsonException ex)
                {
                    _logger.LogError(
                        ex,
                        "Invalid event. Type={EventType}. Sending to DLQ.",
                        eventType);

                    await RecordMetricSafelyAsync(
                        metrics => metrics.IncrementFailedAsync(),
                        stoppingToken);

                    await ForwardToDeadLetterOrRequeueAsync(
                        channel,
                        eventArgs.DeliveryTag,
                        body,
                        eventType,
                        retryCount,
                        stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Failed to process event {EventId}. Type={EventType}, Retry={RetryCount}.",
                        eventId,
                        eventType,
                        retryCount);

                    await RecordMetricSafelyAsync(
                        metrics => metrics.IncrementFailedAsync(),
                        stoppingToken);

                    try
                    {
                        if (retryCount < _settings.MaxRetryCount)
                        {
                            var nextRetryCount = retryCount + 1;

                            await PublishToRetryAsync(
                                channel,
                                body,
                                eventType,
                                nextRetryCount,
                                stoppingToken);

                            await RecordMetricSafelyAsync(
                                metrics => metrics.IncrementRetriedAsync(),
                                stoppingToken);

                            _logger.LogWarning(
                                "Event {EventId} sent to Retry Queue. Attempt {Attempt}/{MaxAttempts}.",
                                eventId,
                                nextRetryCount,
                                _settings.MaxRetryCount);
                        }
                        else
                        {
                            await PublishToDeadLetterAsync(
                                channel,
                                body,
                                eventType,
                                retryCount,
                                stoppingToken);

                            _logger.LogError(
                                "Event {EventId} exceeded retry limit. Sent to DLQ.",
                                eventId);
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
                            eventId);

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

    private async Task ProcessMessageCreatedAsync(
        MessageCreatedEvent messageEvent,
        CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<HistoryDbContext>();

        var alreadyProcessed = await db.ProcessedEvents
            .AnyAsync(
                x => x.EventId == messageEvent.EventId,
                cancellationToken);

        if (alreadyProcessed)
        {
            _logger.LogInformation(
                "Duplicate message event {EventId} ignored.",
                messageEvent.EventId);

            return;
        }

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

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task ProcessConversationClosedAsync(
        ConversationClosedEvent closedEvent,
        CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<HistoryDbContext>();

        var alreadyProcessed = await db.ProcessedConversations
            .AnyAsync(
                x => x.EventId == closedEvent.EventId,
                cancellationToken);

        if (alreadyProcessed)
        {
            _logger.LogInformation(
                "Duplicate conversation-closed event {EventId} ignored.",
                closedEvent.EventId);

            return;
        }

        var processedConversation = new ProcessedConversation
        {
            EventId = closedEvent.EventId,
            ConversationId = closedEvent.ConversationId,
            ClosedAt = closedEvent.ClosedAt,
            ProcessedAt = DateTime.UtcNow
        };

        db.ProcessedConversations.Add(processedConversation);

        await db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Conversation {ConversationId} closed event persisted.",
            closedEvent.ConversationId);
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

    private async Task ForwardToDeadLetterOrRequeueAsync(
        IChannel channel,
        ulong deliveryTag,
        byte[] body,
        string? eventType,
        int retryCount,
        CancellationToken cancellationToken)
    {
        try
        {
            await PublishToDeadLetterAsync(
                channel,
                body,
                eventType,
                retryCount,
                cancellationToken);

            await channel.BasicAckAsync(
                deliveryTag,
                false,
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Could not forward invalid event to DLQ. Requeue original.");

            await channel.BasicNackAsync(
                deliveryTag,
                false,
                true,
                cancellationToken);
        }
    }

    private async Task PublishToRetryAsync(
        IChannel channel,
        byte[] body,
        string? eventType,
        int retryCount,
        CancellationToken cancellationToken)
    {
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            Type = eventType,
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
        string? eventType,
        int retryCount,
        CancellationToken cancellationToken)
    {
        var properties = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json",
            Type = eventType,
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

    private async Task RecordMetricSafelyAsync(
        Func<IMetricsService, Task> recordMetric,
        CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();

            var metrics = scope.ServiceProvider
                .GetRequiredService<IMetricsService>();

            await recordMetric(metrics);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            // Application is stopping.
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Could not record message metric.");
        }
    }
}
