
using Microsoft.EntityFrameworkCore;
using SupportChat.Api.Models;

namespace SupportChat.Api.Data;

public class ChatDbContext : DbContext
{
    public ChatDbContext(DbContextOptions<ChatDbContext> options)
        : base(options)
    {
    }

    // Bảng phiên hỗ trợ
    public DbSet<Conversation> Conversations => Set<Conversation>();

    // Bảng người tham gia
    public DbSet<ConversationParticipant> ConversationParticipants
        => Set<ConversationParticipant>();

    // Bảng tin nhắn
    public DbSet<Message> Messages => Set<Message>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Cấu hình Conversation
        modelBuilder.Entity<Conversation>(entity =>
        {
            entity.HasKey(c => c.Id);

            entity.Property(c => c.Status)
                .HasConversion<string>();

            entity.HasIndex(c => c.CreatedAt);

            // Một Conversation có nhiều Participants
            entity.HasMany(c => c.Participants)
                .WithOne(p => p.Conversation)
                .HasForeignKey(p => p.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);

            // Một Conversation có nhiều Messages
            entity.HasMany(c => c.Messages)
                .WithOne(m => m.Conversation)
                .HasForeignKey(m => m.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Cấu hình ConversationParticipant
        modelBuilder.Entity<ConversationParticipant>(entity =>
        {
            entity.HasKey(p => p.Id);

            entity.Property(p => p.Role)
                .HasConversion<string>();

            entity.HasIndex(p => p.ConversationId);
        });

        // Cấu hình Message
        modelBuilder.Entity<Message>(entity =>
        {
            entity.HasKey(m => m.Id);

            entity.Property(m => m.SenderName)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(m => m.Content)
                .IsRequired()
                .HasMaxLength(2000);

            entity.HasIndex(m => new
            {
                m.ConversationId,
                m.SentAt
            });
        });
    }
}
