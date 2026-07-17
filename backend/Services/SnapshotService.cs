using System.Text.Json;
using GitHubInsightsPro.Data;
using GitHubInsightsPro.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace GitHubInsightsPro.Services;

public sealed class SnapshotService(
    InsightsDbContext db,
    ILogger<SnapshotService> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task EnsureTrackedAsync(string login, string entityType, CancellationToken ct = default)
    {
        login = login.Trim().ToLowerInvariant();
        var exists = await db.TrackedProfiles
            .AnyAsync(p => p.Login == login && p.EntityType == entityType, ct);
        if (exists) return;

        db.TrackedProfiles.Add(new TrackedProfile
        {
            Login = login,
            EntityType = entityType,
            CreatedAt = DateTimeOffset.UtcNow,
            IsActive = true
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task CaptureUserAsync(UserInsights insights, CancellationToken ct = default)
    {
        var login = insights.Profile.Username.Trim().ToLowerInvariant();
        await EnsureTrackedAsync(login, "user", ct);

        var todayStart = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
        var already = await db.ProfileSnapshots.AnyAsync(
            s => s.Login == login && s.EntityType == "user" && s.CapturedAt >= todayStart,
            ct);
        if (already) return;

        db.ProfileSnapshots.Add(new ProfileSnapshot
        {
            Login = login,
            EntityType = "user",
            CapturedAt = DateTimeOffset.UtcNow,
            Followers = insights.Profile.Followers,
            Following = insights.Profile.Following,
            PublicRepos = insights.Profile.PublicRepos,
            TotalStars = insights.Profile.TotalStars,
            TotalForks = insights.Profile.TotalForks,
            TotalContributions = insights.Contributions.TotalContributions,
            TotalCommits = insights.Stats.TotalCommits,
            TotalPRs = insights.Stats.TotalPRs,
            TotalIssues = insights.Stats.TotalIssues,
            LanguagesJson = JsonSerializer.Serialize(insights.Languages, JsonOptions)
        });

        var tracked = await db.TrackedProfiles
            .FirstAsync(p => p.Login == login && p.EntityType == "user", ct);
        tracked.LastSnapshotAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Captured daily snapshot for user {Login}", login);
    }

    public async Task CaptureOrgAsync(OrgInsights insights, CancellationToken ct = default)
    {
        var login = insights.Profile.Login.Trim().ToLowerInvariant();
        await EnsureTrackedAsync(login, "org", ct);

        var todayStart = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
        var already = await db.ProfileSnapshots.AnyAsync(
            s => s.Login == login && s.EntityType == "org" && s.CapturedAt >= todayStart,
            ct);
        if (already) return;

        db.ProfileSnapshots.Add(new ProfileSnapshot
        {
            Login = login,
            EntityType = "org",
            CapturedAt = DateTimeOffset.UtcNow,
            Followers = insights.Profile.Followers,
            Following = insights.Profile.Following,
            PublicRepos = insights.Profile.PublicRepos,
            TotalStars = insights.Profile.TotalStars,
            TotalForks = insights.Profile.TotalForks,
            TotalContributions = 0,
            TotalCommits = 0,
            TotalPRs = 0,
            TotalIssues = insights.Profile.TotalOpenIssues,
            LanguagesJson = JsonSerializer.Serialize(insights.Languages, JsonOptions)
        });

        var tracked = await db.TrackedProfiles
            .FirstAsync(p => p.Login == login && p.EntityType == "org", ct);
        tracked.LastSnapshotAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Captured daily snapshot for org {Login}", login);
    }

    public async Task<TrendsDto?> GetTrendsAsync(
        string login,
        string entityType,
        int days = 90,
        CancellationToken ct = default)
    {
        login = login.Trim().ToLowerInvariant();
        days = Math.Clamp(days, 7, 365);
        var since = DateTimeOffset.UtcNow.AddDays(-days);

        var snapshots = await db.ProfileSnapshots
            .AsNoTracking()
            .Where(s => s.Login == login && s.EntityType == entityType && s.CapturedAt >= since)
            .OrderBy(s => s.CapturedAt)
            .ToListAsync(ct);

        if (snapshots.Count == 0) return null;

        return new TrendsDto
        {
            Login = login,
            EntityType = entityType,
            Days = days,
            Metrics = snapshots.Select(s => new TrendMetricPoint
            {
                CapturedAt = s.CapturedAt,
                Followers = s.Followers,
                Following = s.Following,
                PublicRepos = s.PublicRepos,
                TotalStars = s.TotalStars,
                TotalForks = s.TotalForks,
                TotalContributions = s.TotalContributions,
                TotalCommits = s.TotalCommits,
                TotalPRs = s.TotalPRs,
                TotalIssues = s.TotalIssues
            }).ToList(),
            Languages = snapshots.Select(s => new TrendLanguagePoint
            {
                CapturedAt = s.CapturedAt,
                Languages = JsonSerializer.Deserialize<List<LanguageStat>>(s.LanguagesJson, JsonOptions) ?? []
            }).ToList()
        };
    }

    public async Task<IReadOnlyList<TrackedProfile>> GetDueForSnapshotAsync(
        TimeSpan minInterval,
        CancellationToken ct = default)
    {
        var cutoff = DateTimeOffset.UtcNow - minInterval;
        return await db.TrackedProfiles
            .Where(p => p.IsActive && (p.LastSnapshotAt == null || p.LastSnapshotAt < cutoff))
            .OrderBy(p => p.LastSnapshotAt)
            .Take(50)
            .ToListAsync(ct);
    }
}

public sealed class TrendsDto
{
    public string Login { get; set; } = "";
    public string EntityType { get; set; } = "user";
    public int Days { get; set; }
    public List<TrendMetricPoint> Metrics { get; set; } = [];
    public List<TrendLanguagePoint> Languages { get; set; } = [];
}

public sealed class TrendMetricPoint
{
    public DateTimeOffset CapturedAt { get; set; }
    public int Followers { get; set; }
    public int Following { get; set; }
    public int PublicRepos { get; set; }
    public int TotalStars { get; set; }
    public int TotalForks { get; set; }
    public int TotalContributions { get; set; }
    public int TotalCommits { get; set; }
    public int TotalPRs { get; set; }
    public int TotalIssues { get; set; }
}

public sealed class TrendLanguagePoint
{
    public DateTimeOffset CapturedAt { get; set; }
    public List<LanguageStat> Languages { get; set; } = [];
}
