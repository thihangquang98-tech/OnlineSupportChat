namespace SupportChat.Monitoring.Models;

public class WorkerHeartbeat
{
    public int Id { get; set; } = 1;

    public DateTime LastHeartbeatAt { get; set; }

    public string Status { get; set; } = "Running";
}
