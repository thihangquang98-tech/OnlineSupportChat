
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using SupportChat.Api.Settings;

namespace SupportChat.Api.Services;

public class RabbitMqMonitoringService : IRabbitMqMonitoringService
{
    private readonly HttpClient _httpClient;
    private readonly RabbitMqSettings _settings;

    private static readonly string[] MonitoredQueues =
    [
        "supportchat.message.created",
        "supportchat.message.retry",
        "supportchat.message.deadletter"
    ];

    public RabbitMqMonitoringService(
        HttpClient httpClient,
        IOptions<RabbitMqSettings> options)
    {
        _httpClient = httpClient;
        _settings = options.Value;

        var credentials = $"{_settings.UserName}:{_settings.Password}";
        var encodedCredentials = Convert.ToBase64String(
            Encoding.UTF8.GetBytes(credentials));

        _httpClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Basic", encodedCredentials);
    }

    public async Task<RabbitMqMonitoringResponse> GetQueuesAsync(
        CancellationToken cancellationToken = default)
    {
        var url =
            $"http://{_settings.HostName}:{_settings.ManagementPort}/api/queues/{Uri.EscapeDataString(_settings.VirtualHost)}";

        var rabbitQueues = await _httpClient.GetFromJsonAsync<
            List<RabbitMqQueueApiResponse>>(
                url,
                cancellationToken);

        rabbitQueues ??= [];

        var monitoredQueues = MonitoredQueues
            .Select(queueName =>
            {
                var queue = rabbitQueues.FirstOrDefault(
                    q => q.Name == queueName);

                return new RabbitMqQueueInfo
                {
                    Name = queueName,
                    Messages = queue?.Messages ?? 0,
                    MessagesReady = queue?.MessagesReady ?? 0,
                    MessagesUnacknowledged =
                        queue?.MessagesUnacknowledged ?? 0,
                    Consumers = queue?.Consumers ?? 0,
                    State = queue?.State ?? "not_found"
                };
            })
            .ToList();

        var isHealthy = monitoredQueues.All(
            q => q.State == "running");

        return new RabbitMqMonitoringResponse
        {
            Status = isHealthy ? "Healthy" : "Degraded",
            TotalQueues = monitoredQueues.Count,
            CheckedAt = DateTime.UtcNow,
            Queues = monitoredQueues
        };
    }

    private sealed class RabbitMqQueueApiResponse
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("messages")]
        public int Messages { get; set; }

        [JsonPropertyName("messages_ready")]
        public int MessagesReady { get; set; }

        [JsonPropertyName("messages_unacknowledged")]
        public int MessagesUnacknowledged { get; set; }

        [JsonPropertyName("consumers")]
        public int Consumers { get; set; }

        [JsonPropertyName("state")]
        public string State { get; set; } = string.Empty;
    }
}
