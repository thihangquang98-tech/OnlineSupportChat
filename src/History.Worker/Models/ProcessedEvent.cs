namespace History.Worker.Models;

public class ProcessedEvent
{
    public Guid EventId { get; set; }

    public Guid MessageId { get; set; }

    public Guid ConversationId { get; set; }

    public string SenderName { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime ProcessedAt { get; set; }
}
