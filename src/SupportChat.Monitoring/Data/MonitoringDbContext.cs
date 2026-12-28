using Microsoft.EntityFrameworkCore;
using SupportChat.Monitoring.Models;

namespace SupportChat.Monitoring.Data;

public class MonitoringDbContext : DbContext
{
    public MonitoringDbContext(
        DbContextOptions<MonitoringDbContext> options)
        : base(options) { }

    public DbSet<MetricCounter> MetricCounters => Set<MetricCounter>();

    public DbSet<WorkerHeartbeat> WorkerHeartbeats => Set<WorkerHeartbeat>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<MetricCounter>(entity =>
        {
            entity.ToTable("MetricCounters");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Published).IsRequired();
            entity.Property(x => x.Processed).IsRequired();
            entity.Property(x => x.Failed).IsRequired();
            entity.Property(x => x.Retried).IsRequired();
            entity.Property(x => x.UpdatedAt).IsRequired();
        });

        modelBuilder.Entity<WorkerHeartbeat>(entity =>
        {
            entity.ToTable("WorkerHeartbeats");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.LastHeartbeatAt).IsRequired();
            entity.Property(x => x.Status).IsRequired();
        });
    }
}
