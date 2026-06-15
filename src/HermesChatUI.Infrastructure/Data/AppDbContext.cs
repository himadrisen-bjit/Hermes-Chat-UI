using HermesChatUI.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace HermesChatUI.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<ChatSession> ChatSessions => Set<ChatSession>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ChatSession>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(500);
            e.Property(x => x.Model).HasMaxLength(200);
            e.Property(x => x.Provider).HasMaxLength(100);
            e.Property(x => x.HermesSessionId).HasMaxLength(200);
            e.Property(x => x.TotalCost).HasPrecision(18, 8);
            e.HasMany(x => x.Messages).WithOne(x => x.Session).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ChatMessage>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Content).HasMaxLength(int.MaxValue);
            e.Property(x => x.Cost).HasPrecision(18, 8);
            e.Property(x => x.Role).HasConversion<string>();
        });
    }
}
