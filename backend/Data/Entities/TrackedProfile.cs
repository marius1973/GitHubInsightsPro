namespace GitHubInsightsPro.Data.Entities;

public sealed class TrackedProfile
{
    public int Id { get; set; }
    public string Login { get; set; } = "";
    public string EntityType { get; set; } = "user"; // user | org
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastSnapshotAt { get; set; }
    public bool IsActive { get; set; } = true;
}
