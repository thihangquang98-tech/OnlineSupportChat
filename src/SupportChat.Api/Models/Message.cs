
using System.ComponentModel.DataAnnotations;

namespace SupportChat.Api.Models;

public class Message
{
    public Guid Id { get; set; } = Guid.NewGuid();

    // Tin nhắn thuộc phiên hỗ trợ nào
    public Guid ConversationId { get; set; }

    // Quan hệ với Conversation
    public Conversation Conversation { get; set; } = null!;

    // Tên người gửi
    [Required]
    [MaxLength(100)]
    public string SenderName { get; set; } = string.Empty;

    // Nội dung tin nhắn
    [Required]
    [MaxLength(2000)]
    public string Content { get; set; } = string.Empty;

    // Thời điểm gửi tin nhắn
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
}
