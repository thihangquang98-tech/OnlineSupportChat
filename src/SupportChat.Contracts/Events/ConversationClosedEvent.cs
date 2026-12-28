namespace SupportChat.Contracts.Events;

public class ConversationClosedEvent
{
    public Guid EventId { get; set; }

    public Guid ConversationId { get; set; }

    public DateTime ClosedAt { get; set; }
}