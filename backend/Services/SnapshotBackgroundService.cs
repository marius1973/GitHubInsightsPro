namespace GitHubInsightsPro.Services;

/// <summary>
/// Periodically refreshes tracked profiles so historical trends keep growing
/// even when nobody opens the dashboard.
/// </summary>
public sealed class SnapshotBackgroundService(
    IServiceScopeFactory scopeFactory,
    IConfiguration config,
    ILogger<SnapshotBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalHours = Math.Clamp(config.GetValue("Snapshots:IntervalHours", 6), 1, 24);
        var delay = TimeSpan.FromHours(intervalHours);

        // Small startup delay so the app finishes migrating / warming up
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Snapshot background job failed");
            }

            await Task.Delay(delay, stoppingToken);
        }
    }

    private async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var snapshots = scope.ServiceProvider.GetRequiredService<SnapshotService>();
        var github = scope.ServiceProvider.GetRequiredService<GitHubGraphQLService>();

        if (!github.HasToken)
        {
            logger.LogDebug("Skipping snapshot job — no GitHub token configured");
            return;
        }

        var due = await snapshots.GetDueForSnapshotAsync(TimeSpan.FromHours(20), ct);
        if (due.Count == 0)
        {
            logger.LogDebug("No tracked profiles due for snapshot");
            return;
        }

        logger.LogInformation("Snapshot job: {Count} profile(s) due", due.Count);

        foreach (var profile in due)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                if (profile.EntityType == "user")
                {
                    var insights = await github.GetUserInsightsAsync(profile.Login, ct);
                    if (insights is not null)
                        await snapshots.CaptureUserAsync(insights, ct);
                }
                else
                {
                    var insights = await github.GetOrgInsightsAsync(profile.Login, ct);
                    if (insights is not null)
                        await snapshots.CaptureOrgAsync(insights, ct);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to snapshot {Type} {Login}", profile.EntityType, profile.Login);
            }

            // Gentle pacing to avoid secondary rate limits
            await Task.Delay(TimeSpan.FromSeconds(2), ct);
        }
    }
}
