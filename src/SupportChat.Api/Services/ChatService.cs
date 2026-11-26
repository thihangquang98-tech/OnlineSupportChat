
using Microsoft.EntityFrameworkCore;
using SupportChat.Api.Data;
using SupportChat.Api.Models;

namespace SupportChat.Api.Services;

public class ChatService : IChatService
{
    private readonly ChatDbContext _context;

    public ChatService(ChatDbContext context)
    {
        _context = context;
    }

    public async Task<Message> SendMessageAsync(
        Guid conversationId,
        Guid participantId,
        string content)
    {
        // 1. Kiểm tra nội dung tin nhắn
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new InvalidOperationException(
                "Nội dung tin nhắn không được để trống."
            );
        }

        if (content.Length > 2000)
        {
            throw new InvalidOperationException(
                "Nội dung tin nhắn không được vượt quá 2000 ký tự."
            );
        }

        // 2. Kiểm tra phiên hỗ trợ có tồn tại không
        var conversation = await _context.Conversations
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == conversationId);

        if (conversation == null)
        {
            throw new InvalidOperationException(
                "Không tìm thấy phiên hỗ trợ."
            );
        }

        // 3. Không cho phép gửi tin nhắn vào phiên đã đóng
        if (conversation.Status == ConversationStatus.Closed)
        {
            throw new InvalidOperationException(
                "Không thể gửi tin nhắn trong phiên đã đóng."
            );
        }

        // 4. Kiểm tra người gửi có thuộc phiên hỗ trợ không
        var participant = await _context.ConversationParticipants
            .AsNoTracking()
            .FirstOrDefaultAsync(p =>
                p.Id == participantId &&
                p.ConversationId == conversationId);

        if (participant == null)
        {
            throw new InvalidOperationException(
                "Người gửi không thuộc phiên hỗ trợ này."
            );
        }

        // 5. Tạo tin nhắn mới
        var message = new Message
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            SenderName = participant.DisplayName,
            Content = content.Trim(),
            SentAt = DateTime.UtcNow
        };

        // 6. Lưu tin nhắn vào SQLite
        _context.Messages.Add(message);

        await _context.SaveChangesAsync();

        // 7. Trả về tin nhắn đã lưu
        return message;
    }
}
