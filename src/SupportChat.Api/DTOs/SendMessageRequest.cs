namespace SupportChat.Api.DTOs;

public class SendMessageRequest
{
    public Guid ParticipantId { get; set; }

    public string Content { get; set; } = string.Empty;
}
