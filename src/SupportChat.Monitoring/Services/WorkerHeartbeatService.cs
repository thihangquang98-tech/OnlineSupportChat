
using Microsoft.EntityFrameworkCore;
using SupportChat.Monitoring.Data;

namespace SupportChat.Monitoring.Services;

public class WorkerHeartbeatService
{
    private readonly MonitoringDbContext _dbContext;

    public WorkerHeartbeatService(MonitoringDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task UpdateAsync(
        CancellationToken cancellationToken = default)
    {
        await _dbContext.Database.ExecuteSqlRawAsync(
            """
            CREATE TABLE IF NOT EXISTS "WorkerHeartbeats" (
                "Id" INTEGER NOT NULL PRIMARY KEY,
                "LastHeartbeatAt" TEXT NOT NULL,
                "Status" TEXT NOT NULL
            );
            """,
            cancellationToken);

        await _dbContext.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO "WorkerHeartbeats"
                ("Id", "LastHeartbeatAt", "Status")
            VALUES (1, CURRENT_TIMESTAMP, 'Running')
            ON CONFLICT("Id")
            DO UPDATE SET
                "LastHeartbeatAt" = CURRENT_TIMESTAMP,
                "Status" = 'Running';
            """,
            cancellationToken);
    }
}
