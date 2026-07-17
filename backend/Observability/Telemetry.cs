using System.Diagnostics;

namespace GitHubInsightsPro.Observability;

public static class Telemetry
{
    public const string ServiceName = "GitHubInsightsPro";
    public const string ServiceVersion = "1.1.0";

    /// <summary>Custom spans for GitHub GraphQL, Redis cache, etc.</summary>
    public static readonly ActivitySource Source = new(ServiceName, ServiceVersion);

    public static Activity? StartGitHubGraphql(string operation)
    {
        var activity = Source.StartActivity("github.graphql", ActivityKind.Client);
        if (activity is null) return null;
        activity.SetTag("peer.service", "github");
        activity.SetTag("db.system", "graphql");
        activity.SetTag("graphql.operation", operation);
        return activity;
    }

    public static Activity? StartRedis(string operation, string? cacheKey = null)
    {
        var activity = Source.StartActivity("redis." + operation, ActivityKind.Client);
        if (activity is null) return null;
        activity.SetTag("peer.service", "redis");
        activity.SetTag("db.system", "redis");
        if (!string.IsNullOrEmpty(cacheKey))
            activity.SetTag("cache.key", cacheKey);
        return activity;
    }
}
