using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace GitHubInsightsPro.Observability;

/// <summary>Ping Redis via the app's shared multiplexer (avoids a second StackExchange.Redis package).</summary>
public sealed class MultiplexerRedisHealthCheck(IConnectionMultiplexer mux) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var pong = await mux.GetDatabase().PingAsync();
            return HealthCheckResult.Healthy($"pong {pong.TotalMilliseconds:0}ms");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Redis ping failed", ex);
        }
    }
}
