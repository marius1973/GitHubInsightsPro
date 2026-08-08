using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using StackExchange.Redis;

namespace GitHubInsightsPro.Observability;

public static class HealthCheckExtensions
{
    public static IServiceCollection AddAppHealthChecks(
        this IServiceCollection services,
        IConfiguration config)
    {
        var postgres = config.GetConnectionString("Postgres")
            ?? "Host=localhost;Port=5432;Database=github_insights;Username=insights;Password=insights";

        services.AddHealthChecks()
            .AddNpgSql(postgres, name: "postgres", tags: ["ready", "db"])
            .Add(new HealthCheckRegistration(
                name: "redis",
                factory: sp => new MultiplexerRedisHealthCheck(sp.GetRequiredService<IConnectionMultiplexer>()),
                failureStatus: HealthStatus.Unhealthy,
                tags: ["ready", "cache"]));

        return services;
    }

    public static WebApplication MapAppHealthChecks(this WebApplication app)
    {
        // Liveness: process is up (no dependency checks)
        app.MapGet("/health/live", () => Results.Ok(new
        {
            status = "Healthy",
            check = "live",
            timestamp = DateTime.UtcNow
        })).DisableRateLimiting();

        // Readiness: postgres + redis
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains("ready"),
            ResponseWriter = WriteJsonAsync
        }).DisableRateLimiting();

        // Full detail (orchestrators / ops dashboards)
        app.MapHealthChecks("/health", new HealthCheckOptions
        {
            ResponseWriter = WriteJsonAsync
        }).DisableRateLimiting();

        return app;
    }

    private static async Task WriteJsonAsync(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        context.Response.StatusCode = report.Status == HealthStatus.Healthy
            ? StatusCodes.Status200OK
            : StatusCodes.Status503ServiceUnavailable;

        var payload = new
        {
            status = report.Status.ToString(),
            totalDurationMs = Math.Round(report.TotalDuration.TotalMilliseconds, 2),
            timestamp = DateTime.UtcNow,
            service = Telemetry.ServiceName,
            entries = report.Entries.ToDictionary(
                e => e.Key,
                e => new
                {
                    status = e.Value.Status.ToString(),
                    durationMs = Math.Round(e.Value.Duration.TotalMilliseconds, 2),
                    description = e.Value.Description,
                    error = e.Value.Exception?.Message
                })
        };

        await context.Response.WriteAsync(JsonSerializer.Serialize(payload, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        }));
    }
}
