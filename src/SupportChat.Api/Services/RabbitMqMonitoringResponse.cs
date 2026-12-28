namespace SupportChat.Api.Services;

public class RabbitMqMonitoringResponse
{
    public string Status { get; set; } = string.Empty;

    public int TotalQueues { get; set; }

    public DateTime CheckedAt { get; set; }

    public List<RabbitMqQueueInfo> Queues { get; set; } = [];
}

public class RabbitMqQueueInfo
{
    public string Name { get; set; } = string.Empty;

    public int Messages { get; set; }

    public int MessagesReady { get; set; }

    public int MessagesUnacknowledged { get; set; }

    public int Consumers { get; set; }

    public string State { get; set; } = string.Empty;
}