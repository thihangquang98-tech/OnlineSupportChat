
using System.Text.Json;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using SupportChat.Contracts.Events;
using SupportChat.Api.Settings;

namespace SupportChat.Api.Services;

public class RabbitMqPublisher : IRabbitMqPublisher, IAsyncDisposable
{
    private readonly RabbitMqSettings _settings;
    private readonly SemaphoreSlim _publishLock = new(1, 1);

    private IConnection? _connection;
    private IChannel? _channel;

    public RabbitMqPublisher(IOptions<RabbitMqSettings> options)
    {
        _settings = options.Value;
    }

    public async Task PublishMessageCreatedAsync(
        MessageCreatedEvent messageEvent,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(messageEvent);

        await _publishLock.WaitAsync(cancellationToken);

        try
        {
            await EnsureChannelAsync(cancellationToken);

            // Chuyển event thành JSON
            var body = JsonSerializer.SerializeToUtf8Bytes(messageEvent);

            // Cấu hình message bền vững
            var properties = new BasicProperties
            {
                ContentType = "application/json",
                DeliveryMode = DeliveryModes.Persistent,
                MessageId = messageEvent.EventId.ToString(),
                Type = nameof(MessageCreatedEvent)
            };

            // Gửi message và chờ Publisher Confirm
            await _channel!.BasicPublishAsync(
                exchange: _settings.Exchange,
                routingKey: _settings.RoutingKey,
                mandatory: true,
                basicProperties: properties,
                body: body,
                cancellationToken: cancellationToken
            );
        }
        finally
        {
            _publishLock.Release();
        }
    }

    private async Task EnsureChannelAsync(
        CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true } &&
            _channel is { IsOpen: true })
        {
            return;
        }

        await DisposeConnectionAsync();

        var factory = new ConnectionFactory
        {
            HostName = _settings.HostName,
            Port = _settings.Port,
            UserName = _settings.UserName,
            Password = _settings.Password,
            VirtualHost = _settings.VirtualHost
        };

        // Tạo kết nối RabbitMQ
        _connection = await factory.CreateConnectionAsync(
            cancellationToken
        );

        // Tạo channel có bật Publisher Confirms
        _channel = await _connection.CreateChannelAsync(
            new CreateChannelOptions(
                publisherConfirmationsEnabled: true,
                publisherConfirmationTrackingEnabled: true
            ),
            cancellationToken
        );

        // Khai báo Topic Exchange
        await _channel.ExchangeDeclareAsync(
            exchange: _settings.Exchange,
            type: ExchangeType.Topic,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken
        );
    }

    private async Task DisposeConnectionAsync()
    {
        if (_channel != null)
        {
            await _channel.DisposeAsync();
            _channel = null;
        }

        if (_connection != null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _publishLock.WaitAsync();

        try
        {
            await DisposeConnectionAsync();
        }
        finally
        {
            _publishLock.Release();
            _publishLock.Dispose();
        }
    }
}

