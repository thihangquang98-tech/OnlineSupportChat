namespace SupportChat.Contracts.Events;

public class MessageCreatedEvent
{
    public Guid EventId { get; set; } = Guid.NewGuid();

    public Guid MessageId { get; set; }

    public Guid ConversationId { get; set; }

    public string SenderName { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }
}
