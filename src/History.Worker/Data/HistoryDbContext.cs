using History.Worker.Models;
using Microsoft.EntityFrameworkCore;

namespace History.Worker.Data;

public class HistoryDbContext : DbContext
{
    public HistoryDbContext(DbContextOptions<HistoryDbContext> options)
        : base(options)
    {
    }

    public DbSet<ProcessedEvent> ProcessedEvents => Set<ProcessedEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ProcessedEvent>(entity =>
        {
            entity.HasKey(x => x.EventId);

            entity.Property(x => x.SenderName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(x => x.Content)
                .IsRequired();

            entity.HasIndex(x => x.MessageId);
            entity.HasIndex(x => x.ProcessedAt);
        });
    }
}
