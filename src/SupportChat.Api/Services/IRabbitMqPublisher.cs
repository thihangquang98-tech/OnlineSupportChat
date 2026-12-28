
using SupportChat.Contracts.Events;

namespace SupportChat.Api.Services;

public interface IRabbitMqPublisher
{
    Task PublishMessageCreatedAsync(
        MessageCreatedEvent messageEvent,
        CancellationToken cancellationToken = default);

    Task PublishConversationClosedAsync(
        ConversationClosedEvent closedEvent,
        CancellationToken cancellationToken = default);
}
