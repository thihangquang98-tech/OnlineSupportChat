
using System.ComponentModel.DataAnnotations;

namespace SupportChat.Api.Models;

public class Conversation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [MaxLength(100)]
    public string CustomerName { get; set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string Subject { get; set; } = string.Empty;

    public ConversationStatus Status { get; set; }
        = ConversationStatus.Waiting;

    public DateTime CreatedAt { get; set; }
        = DateTime.UtcNow;

    public DateTime? ClosedAt { get; set; }

    // Danh sách người tham gia phiên hỗ trợ
    public ICollection<ConversationParticipant> Participants { get; set; }
        = new List<ConversationParticipant>();

    // Danh sách tin nhắn thuộc phiên hỗ trợ
    public ICollection<Message> Messages { get; set; }
        = new List<Message>();
}
