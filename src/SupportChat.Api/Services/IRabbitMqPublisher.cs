
using SupportChat.Api.Events;

namespace SupportChat.Api.Services;

public interface IRabbitMqPublisher
{
    Task PublishMessageCreatedAsync(
        MessageCreatedEvent messageEvent,
        CancellationToken cancellationToken = default);
}
