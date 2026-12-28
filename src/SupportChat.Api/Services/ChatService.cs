
using Microsoft.EntityFrameworkCore;
using SupportChat.Api.Data;
using SupportChat.Api.Models;
using SupportChat.Contracts.Events;

namespace SupportChat.Api.Services;

public class ChatService : IChatService
{
    private readonly ChatDbContext _context;
    private readonly IRabbitMqPublisher _rabbitMqPublisher;

    public ChatService(
        ChatDbContext context,
        IRabbitMqPublisher rabbitMqPublisher)
    {
        _context = context;
        _rabbitMqPublisher = rabbitMqPublisher;
    }

    // Gửi tin nhắn và publish sự kiện lên RabbitMQ
    public async Task<Message> SendMessageAsync(
        Guid conversationId,
        Guid participantId,
        string content)
    {
        // 1. Kiểm tra nội dung tin nhắn
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new InvalidOperationException(
                "Nội dung tin nhắn không được để trống.");
        }

        if (content.Length > 2000)
        {
            throw new InvalidOperationException(
                "Nội dung tin nhắn không được vượt quá 2000 ký tự.");
        }

        // 2. Kiểm tra phiên hỗ trợ
        var conversation = await _context.Conversations
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == conversationId);

        if (conversation == null)
        {
            throw new InvalidOperationException(
                "Không tìm thấy phiên hỗ trợ.");
        }

        // 3. Kiểm tra trạng thái phiên
        if (conversation.Status == ConversationStatus.Closed)
        {
            throw new InvalidOperationException(
                "Không thể gửi tin nhắn trong phiên đã đóng.");
        }

        // 4. Kiểm tra người tham gia
        var participant = await _context.ConversationParticipants
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == participantId);

        if (participant == null)
        {
            throw new InvalidOperationException(
                $"Không tìm thấy Participant có ID: {participantId}");
        }

        // 5. Kiểm tra người tham gia có thuộc phiên này không
        if (participant.ConversationId != conversationId)
        {
            throw new InvalidOperationException(
                "Participant không thuộc cuộc hội thoại này.");
        }

        // 6. Tạo tin nhắn
        var message = new Message
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            SenderName = participant.DisplayName,
            Content = content.Trim(),
            SentAt = DateTime.UtcNow
        };

        // 7. Lưu tin nhắn vào database của Chat API
        _context.Messages.Add(message);
        await _context.SaveChangesAsync();

        // 8. Tạo sự kiện MessageCreatedEvent
        var messageEvent = new MessageCreatedEvent
        {
            MessageId = message.Id,
            ConversationId = message.ConversationId,
            SenderName = message.SenderName,
            Content = message.Content,
            CreatedAt = message.SentAt
        };

        // 9. Publish sự kiện lên RabbitMQ
        await _rabbitMqPublisher.PublishMessageCreatedAsync(
            messageEvent);

        return message;
    }

    // Lấy lịch sử tin nhắn theo ConversationId
    public async Task<List<Message>?> GetMessagesAsync(
        Guid conversationId)
    {
        // 1. Kiểm tra phiên hỗ trợ có tồn tại không
        var conversationExists = await _context.Conversations
            .AsNoTracking()
            .AnyAsync(c => c.Id == conversationId);

        if (!conversationExists)
        {
            return null;
        }

        // 2. Lấy danh sách tin nhắn và sắp xếp theo thời gian
        return await _context.Messages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.SentAt)
            .ThenBy(m => m.Id)
            .ToListAsync();
    }
}
