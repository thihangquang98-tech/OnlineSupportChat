namespace SupportChat.Api.Services;

public interface IRabbitMqMonitoringService
{
    Task<RabbitMqMonitoringResponse> GetQueuesAsync(
        CancellationToken cancellationToken = default);
}