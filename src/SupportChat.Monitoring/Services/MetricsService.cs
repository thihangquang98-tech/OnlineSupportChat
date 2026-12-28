
using Microsoft.EntityFrameworkCore;
using SupportChat.Monitoring.Data;

namespace SupportChat.Monitoring.Services;

public class MetricsService : IMetricsService
{
    private readonly MonitoringDbContext _dbContext;

    public MetricsService(MonitoringDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    private async Task IncrementAsync(
        string metric,
        CancellationToken cancellationToken)
    {
        var sql = metric switch
        {
            "Published" => """
                INSERT INTO "MetricCounters"
                    ("Id", "Published", "Processed", "Failed", "Retried", "UpdatedAt")
                VALUES (1, 1, 0, 0, 0, CURRENT_TIMESTAMP)
                ON CONFLICT("Id")
                DO UPDATE SET
                    "Published" = "Published" + 1,
                    "UpdatedAt" = CURRENT_TIMESTAMP;
                """,

            "Processed" => """
                INSERT INTO "MetricCounters"
                    ("Id", "Published", "Processed", "Failed", "Retried", "UpdatedAt")
                VALUES (1, 0, 1, 0, 0, CURRENT_TIMESTAMP)
                ON CONFLICT("Id")
                DO UPDATE SET
                    "Processed" = "Processed" + 1,
                    "UpdatedAt" = CURRENT_TIMESTAMP;
                """,

            "Failed" => """
                INSERT INTO "MetricCounters"
                    ("Id", "Published", "Processed", "Failed", "Retried", "UpdatedAt")
                VALUES (1, 0, 0, 1, 0, CURRENT_TIMESTAMP)
                ON CONFLICT("Id")
                DO UPDATE SET
                    "Failed" = "Failed" + 1,
                    "UpdatedAt" = CURRENT_TIMESTAMP;
                """,

            "Retried" => """
                INSERT INTO "MetricCounters"
                    ("Id", "Published", "Processed", "Failed", "Retried", "UpdatedAt")
                VALUES (1, 0, 0, 0, 1, CURRENT_TIMESTAMP)
                ON CONFLICT("Id")
                DO UPDATE SET
                    "Retried" = "Retried" + 1,
                    "UpdatedAt" = CURRENT_TIMESTAMP;
                """,

            _ => throw new ArgumentException("Invalid metric name.")
        };

        await _dbContext.Database.ExecuteSqlRawAsync(
            sql,
            cancellationToken);
    }

    public Task IncrementPublishedAsync(CancellationToken cancellationToken = default)
        => IncrementAsync("Published", cancellationToken);

    public Task IncrementProcessedAsync(CancellationToken cancellationToken = default)
        => IncrementAsync("Processed", cancellationToken);

    public Task IncrementFailedAsync(CancellationToken cancellationToken = default)
        => IncrementAsync("Failed", cancellationToken);

    public Task IncrementRetriedAsync(CancellationToken cancellationToken = default)
        => IncrementAsync("Retried", cancellationToken);
}
