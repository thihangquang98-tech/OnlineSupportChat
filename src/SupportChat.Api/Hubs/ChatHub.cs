
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SupportChat.Api.Data;
using SupportChat.Api.Models;
using SupportChat.Api.Services;

namespace SupportChat.Api.Hubs;

public class ChatHub : Hub
{
    private readonly IChatService _chatService;
    private readonly ChatDbContext _context;

    private const string JoinedKeyPrefix = "joined:";

    public ChatHub(
        IChatService chatService,
        ChatDbContext context)
    {
        _chatService = chatService;
        _context = context;
    }

    // Tạo tên Group từ ConversationId
    private static string GetGroupName(Guid conversationId)
    {
        return $"conversation-{conversationId}";
    }

    // Tạo khóa lưu ParticipantId trong Context.Items
    private static string GetJoinedKey(Guid conversationId)
    {
        return $"{JoinedKeyPrefix}{conversationId}";
    }

    // Tham gia một phiên hỗ trợ
    public async Task JoinConversation(
        Guid conversationId,
        Guid participantId)
    {
        var conversation = await _context.Conversations
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == conversationId);

        if (conversation == null)
        {
            throw new HubException(
                "Không tìm thấy phiên hỗ trợ."
            );
        }

        if (conversation.Status == ConversationStatus.Closed)
        {
            throw new HubException(
                "Phiên hỗ trợ đã đóng."
            );
        }

        var participant = await _context.ConversationParticipants
            .AsNoTracking()
            .FirstOrDefaultAsync(p =>
                p.Id == participantId &&
                p.ConversationId == conversationId);

        if (participant == null)
        {
            throw new HubException(
                "Người tham gia không thuộc phiên hỗ trợ này."
            );
        }

        var joinedKey = GetJoinedKey(conversationId);

        // Không cho phép một kết nối đổi danh tính
        // sau khi đã tham gia phiên
        lock (Context.Items)
        {
            if (Context.Items.TryGetValue(
                    joinedKey,
                    out var existingParticipant))
            {
                if (existingParticipant is Guid existingId &&
                    existingId != participantId)
                {
                    throw new HubException(
                        "Kết nối này đã tham gia phiên bằng một tài khoản khác."
                    );
                }
            }
        }

        await Groups.AddToGroupAsync(
            Context.ConnectionId,
            GetGroupName(conversationId)
        );

        // Lưu chính xác ParticipantId đã tham gia
        lock (Context.Items)
        {
            Context.Items[joinedKey] = participantId;
        }

        await Clients.Caller.SendAsync(
            "JoinedConversation",
            conversationId,
            participant.DisplayName
        );
    }

    // Gửi tin nhắn trong phiên hỗ trợ
    public async Task SendMessage(
        Guid conversationId,
        Guid participantId,
        string content)
    {
        Guid? joinedParticipantId;

        // Lấy ParticipantId đã được xác nhận khi Join
        lock (Context.Items)
        {
            joinedParticipantId =
                Context.Items.TryGetValue(
                    GetJoinedKey(conversationId),
                    out var joined
                )
                && joined is Guid id
                    ? id
                    : null;
        }

        if (joinedParticipantId == null)
        {
            throw new HubException(
                "Bạn phải tham gia phiên hỗ trợ trước khi gửi tin nhắn."
            );
        }

        // Kiểm tra ParticipantId gửi tin nhắn
        // có trùng với ParticipantId đã Join hay không
        if (joinedParticipantId.Value != participantId)
        {
            throw new HubException(
                "ParticipantId không khớp với người tham gia đã đăng nhập vào phiên."
            );
        }

        try
        {
            var message = await _chatService.SendMessageAsync(
                conversationId,
                participantId,
                content
            );

            // Chỉ gửi tin nhắn đến các kết nối
            // thuộc Group của phiên hiện tại
            await Clients.Group(GetGroupName(conversationId))
                .SendAsync(
                    "ReceiveMessage",
                    message.Id,
                    message.ConversationId,
                    message.SenderName,
                    message.Content,
                    message.SentAt
                );
        }
        catch (InvalidOperationException ex)
        {
            throw new HubException(ex.Message);
        }
    }

    // Rời khỏi phiên hỗ trợ
    public async Task LeaveConversation(Guid conversationId)
    {
        await Groups.RemoveFromGroupAsync(
            Context.ConnectionId,
            GetGroupName(conversationId)
        );

        lock (Context.Items)
        {
            Context.Items.Remove(
                GetJoinedKey(conversationId)
            );
        }
    }
}
