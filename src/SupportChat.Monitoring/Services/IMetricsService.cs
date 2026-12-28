
namespace SupportChat.Monitoring.Services;

public interface IMetricsService
{
    Task IncrementPublishedAsync(
        CancellationToken cancellationToken = default);

    Task IncrementProcessedAsync(
        CancellationToken cancellationToken = default);

    Task IncrementFailedAsync(
        CancellationToken cancellationToken = default);

    Task IncrementRetriedAsync(
        CancellationToken cancellationToken = default);
}
