
namespace History.Worker.Settings;

public class RabbitMqSettings
{
    public const string SectionName = "RabbitMq";

    public string HostName { get; set; } = "localhost";
    public int Port { get; set; } = 5672;
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string VirtualHost { get; set; } = "/";

    // Main Queue
    public string Exchange { get; set; } = string.Empty;
    public string Queue { get; set; } = string.Empty;
    public string RoutingKey { get; set; } = string.Empty;

    // Retry Queue
    public string RetryExchange { get; set; } = string.Empty;
    public string RetryQueue { get; set; } = string.Empty;
    public string RetryRoutingKey { get; set; } = string.Empty;
    public int RetryDelayMilliseconds { get; set; } = 10000;
    public int MaxRetryCount { get; set; } = 3;

    // Dead Letter Queue
    public string DeadLetterExchange { get; set; } = string.Empty;
    public string DeadLetterQueue { get; set; } = string.Empty;
    public string DeadLetterRoutingKey { get; set; } = string.Empty;
}
