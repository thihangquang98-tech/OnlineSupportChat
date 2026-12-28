namespace History.Worker.Models;

public class ProcessedConversation
{
    public Guid EventId { get; set; }

    public Guid ConversationId { get; set; }

    public DateTime ClosedAt { get; set; }

    public DateTime ProcessedAt { get; set; }
}