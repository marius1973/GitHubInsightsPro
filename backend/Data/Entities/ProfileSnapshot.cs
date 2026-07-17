namespace GitHubInsightsPro.Data.Entities;

public sealed class ProfileSnapshot
{
    public long Id { get; set; }
    public string Login { get; set; } = "";
    public string EntityType { get; set; } = "user";
    public DateTimeOffset CapturedAt { get; set; } = DateTimeOffset.UtcNow;

    public int Followers { get; set; }
    public int Following { get; set; }
    public int PublicRepos { get; set; }
    public int TotalStars { get; set; }
    public int TotalForks { get; set; }
    public int TotalContributions { get; set; }
    public int TotalCommits { get; set; }
    public int TotalPRs { get; set; }
    public int TotalIssues { get; set; }

    /// <summary>JSON array of { language, bytes, percentage }.</summary>
    public string LanguagesJson { get; set; } = "[]";
}
