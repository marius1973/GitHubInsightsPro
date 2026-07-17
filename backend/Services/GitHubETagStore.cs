using System.Security.Cryptography;
using System.Text;
using StackExchange.Redis;

namespace GitHubInsightsPro.Services;

/// <summary>
/// Stores GitHub GraphQL response bodies keyed by request payload hash,
/// together with their ETag for conditional If-None-Match revalidation.
/// A 304 from GitHub does not consume primary rate-limit budget.
/// </summary>
public sealed class GitHubETagStore
{
    private static readonly TimeSpan Ttl = TimeSpan.FromHours(24);
    private readonly IConnectionMultiplexer _redis;

    public GitHubETagStore(IConnectionMultiplexer redis) => _redis = redis;

    public static string KeyForPayload(string payload)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return "gql-etag:" + Convert.ToHexString(hash)[..32].ToLowerInvariant();
    }

    public async Task<(string? ETag, string? Body)> GetAsync(string cacheKey)
    {
        var db = _redis.GetDatabase();
        var entries = await db.HashGetAllAsync(cacheKey);
        if (entries.Length == 0) return (null, null);

        string? etag = null;
        string? body = null;
        foreach (var entry in entries)
        {
            if (entry.Name == "etag") etag = entry.Value;
            else if (entry.Name == "body") body = entry.Value;
        }
        return (etag, body);
    }

    public async Task SetAsync(string cacheKey, string etag, string body)
    {
        var db = _redis.GetDatabase();
        await db.HashSetAsync(cacheKey,
        [
            new HashEntry("etag", etag),
            new HashEntry("body", body)
        ]);
        await db.KeyExpireAsync(cacheKey, Ttl);
    }
}
