using GitHubInsightsPro.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace GitHubInsightsPro.Data;

public sealed class InsightsDbContext(DbContextOptions<InsightsDbContext> options) : DbContext(options)
{
    public DbSet<TrackedProfile> TrackedProfiles => Set<TrackedProfile>();
    public DbSet<ProfileSnapshot> ProfileSnapshots => Set<ProfileSnapshot>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TrackedProfile>(e =>
        {
            e.HasIndex(x => new { x.Login, x.EntityType }).IsUnique();
            e.Property(x => x.Login).HasMaxLength(100);
            e.Property(x => x.EntityType).HasMaxLength(16);
        });

        modelBuilder.Entity<ProfileSnapshot>(e =>
        {
            e.HasIndex(x => new { x.Login, x.EntityType, x.CapturedAt });
            e.Property(x => x.Login).HasMaxLength(100);
            e.Property(x => x.EntityType).HasMaxLength(16);
            e.Property(x => x.LanguagesJson).HasColumnType("jsonb");
        });
    }
}
