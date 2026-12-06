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
            // Initialize the history database
            using (var scope = _scopeFactory.CreateScope())
            {
                var db = scope.ServiceProvider
                    .GetRequiredService<HistoryDbContext>();

                await db.Database.EnsureCreatedAsync(stoppingToken);
            }

            // Configure RabbitMQ connection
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

            await using var channel =
                await connection.CreateChannelAsync(
                    cancellationToken: stoppingToken);

            // Declare exchange, queue and binding
            await channel.ExchangeDeclareAsync(
                exchange: _settings.Exchange,
                type: ExchangeType.Topic,
                durable: true,
                autoDelete: false,
                arguments: null,
                cancellationToken: stoppingToken);

            await channel.QueueDeclareAsync(
                queue: _settings.Queue,
                durable: true,
                exclusive: false,
                autoDelete: false,
                arguments: null,
                cancellationToken: stoppingToken);

            await channel.QueueBindAsync(
                queue: _settings.Queue,
                exchange: _settings.Exchange,
                routingKey: _settings.RoutingKey,
                arguments: null,
                cancellationToken: stoppingToken);

            // Process one message at a time
            await channel.BasicQosAsync(
                prefetchSize: 0,
                prefetchCount: 1,
                global: false,
                cancellationToken: stoppingToken);

            var consumer = new AsyncEventingBasicConsumer(channel);

            consumer.ReceivedAsync += async (_, eventArgs) =>
            {
                MessageCreatedEvent? messageEvent;

                // Deserialize the incoming event
                try
                {
                    messageEvent =
                        JsonSerializer.Deserialize<MessageCreatedEvent>(
                            eventArgs.Body.Span);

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
                        "Invalid RabbitMQ event. Message will be rejected.");

                    await channel.BasicNackAsync(
                        deliveryTag: eventArgs.DeliveryTag,
                        multiple: false,
                        requeue: false,
                        cancellationToken: stoppingToken);

                    return;
                }

                try
                {
                    using var scope = _scopeFactory.CreateScope();

                    var db = scope.ServiceProvider
                        .GetRequiredService<HistoryDbContext>();

                    // Check whether this event was already processed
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
                            deliveryTag: eventArgs.DeliveryTag,
                            multiple: false,
                            cancellationToken: stoppingToken);

                        return;
                    }

                    // Save the processed event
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

                    // Acknowledge only after successful database save
                    await channel.BasicAckAsync(
                        deliveryTag: eventArgs.DeliveryTag,
                        multiple: false,
                        cancellationToken: stoppingToken);

                    _logger.LogInformation(
                        "Successfully processed event {EventId} from {SenderName}.",
                        messageEvent.EventId,
                        messageEvent.SenderName);
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Failed to process event {EventId}. Message will be requeued.",
                        messageEvent.EventId);

                    await channel.BasicNackAsync(
                        deliveryTag: eventArgs.DeliveryTag,
                        multiple: false,
                        requeue: true,
                        cancellationToken: stoppingToken);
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
            _logger.LogError(ex, "History Worker encountered an error.");
            throw;
        }
    }
}
