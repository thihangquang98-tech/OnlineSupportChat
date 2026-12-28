
using SupportChat.Api.Models;

namespace SupportChat.Api.Services;

public interface IChatService
{
    Task<Message> SendMessageAsync(
        Guid conversationId,
        Guid participantId,
        string content
    );

    Task<List<Message>?> GetMessagesAsync(
        Guid conversationId
    );
}
