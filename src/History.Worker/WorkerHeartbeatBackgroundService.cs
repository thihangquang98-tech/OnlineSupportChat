
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SupportChat.Monitoring.Services;

namespace History.Worker;

public class WorkerHeartbeatBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<WorkerHeartbeatBackgroundService> _logger;

    public WorkerHeartbeatBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<WorkerHeartbeatBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Worker heartbeat service started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();

                var heartbeat = scope.ServiceProvider
                    .GetRequiredService<WorkerHeartbeatService>();

                await heartbeat.UpdateAsync(stoppingToken);

                _logger.LogInformation(
                    "History Worker heartbeat updated at {Time}.",
                    DateTime.UtcNow);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Failed to update History Worker heartbeat.");
            }

            await Task.Delay(
                TimeSpan.FromSeconds(10),
                stoppingToken);
        }

        _logger.LogInformation(
            "Worker heartbeat service stopped.");
    }
}
