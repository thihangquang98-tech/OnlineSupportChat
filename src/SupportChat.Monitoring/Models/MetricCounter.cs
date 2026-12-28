
namespace SupportChat.Monitoring.Models;

public class MetricCounter
{
    public int Id { get; set; } = 1;

    public long Published { get; set; }

    public long Processed { get; set; }

    public long Failed { get; set; }

    public long Retried { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
