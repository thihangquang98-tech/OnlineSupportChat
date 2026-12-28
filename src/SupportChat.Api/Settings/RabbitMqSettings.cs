
namespace SupportChat.Api.Settings;

public class RabbitMqSettings
{
    public const string SectionName = "RabbitMq";

    public string HostName { get; set; } = "localhost";

    public int Port { get; set; } = 5674;

    public int ManagementPort { get; set; } = 15674;

    public string UserName { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string VirtualHost { get; set; } = "/";

    public string Exchange { get; set; } = string.Empty;

    public string RoutingKey { get; set; } = string.Empty;
}
