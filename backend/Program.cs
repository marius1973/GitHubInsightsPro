using GitHubInsightsPro.Data;
using GitHubInsightsPro.Observability;
using GitHubInsightsPro.Services;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Http.Resilience;
using Npgsql;
using Octokit;
using Polly;
using Polly.CircuitBreaker;
using Sentry;
using StackExchange.Redis;
using System.Diagnostics;
using System.Text.Json;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Normalize cloud URIs (Neon postgresql://, Render redis://) before DI/health use them
builder.Configuration["ConnectionStrings:Postgres"] = NormalizePostgresConnection(
    builder.Configuration.GetConnectionString("Postgres")
    ?? "Host=localhost;Port=5432;Database=github_insights;Username=insights;Password=insights");
builder.Configuration["ConnectionStrings:Redis"] = NormalizeRedisConnection(
    builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379");

builder.AddObservability();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddAppHealthChecks(builder.Configuration);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var ra)
            ? (int)ra.TotalSeconds
            : 60;
        context.HttpContext.Response.Headers["Retry-After"] = retryAfter.ToString();
        await context.HttpContext.Response.WriteAsync(
            JsonSerializer.Serialize(new
            {
                error = "Rate limit exceeded",
                retryAfterSeconds = retryAfter,
                message = "Too many requests. Please try again later."
            }),
            cancellationToken);
    };

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
    {
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: ip,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 100,
                QueueLimit = 0,
                Window = TimeSpan.FromMinutes(1)
            });
    });

    options.AddPolicy("github-api", httpContext =>
    {
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetSlidingWindowLimiter(
            partitionKey: ip,
            factory: _ => new SlidingWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 10,
                QueueLimit = 0,
                Window = TimeSpan.FromMinutes(1),
                SegmentsPerWindow = 4
            });
    });
});

builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
    ConnectionMultiplexer.Connect(builder.Configuration.GetConnectionString("Redis")!));

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<GitHubETagStore>();
builder.Services.AddScoped<IGitHubTokenAccessor, HttpGitHubTokenAccessor>();
builder.Services.AddSingleton<CardRenderService>();

builder.Services.AddDbContext<InsightsDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Postgres")));

builder.Services.AddScoped<SnapshotService>();
builder.Services.AddHostedService<SnapshotBackgroundService>();
builder.Services.AddHttpClient("github-oauth");

// GraphQL client + Polly resilience (retry/backoff + circuit breaker)
builder.Services.AddHttpClient<GitHubGraphQLService>()
    .AddResilienceHandler("github-graphql", pipeline =>
    {
        pipeline.AddRetry(new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = 3,
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
            Delay = TimeSpan.FromSeconds(1),
            ShouldHandle = args =>
            {
                if (args.Outcome.Exception is HttpRequestException or TimeoutException)
                    return PredicateResult.True();

                if (args.Outcome.Result is not HttpResponseMessage response)
                    return PredicateResult.False();

                var code = (int)response.StatusCode;
                // Transient + secondary rate limits (often 403 without useful headers)
                if (code is 408 or 429 or 500 or 502 or 503 or 504)
                    return PredicateResult.True();

                if (code == 403)
                    return PredicateResult.True();

                return PredicateResult.False();
            }
        });

        pipeline.AddCircuitBreaker(new HttpCircuitBreakerStrategyOptions
        {
            SamplingDuration = TimeSpan.FromSeconds(60),
            FailureRatio = 0.5,
            MinimumThroughput = 5,
            BreakDuration = TimeSpan.FromSeconds(30),
            ShouldHandle = args =>
            {
                if (args.Outcome.Exception is HttpRequestException or TimeoutException)
                    return PredicateResult.True();

                if (args.Outcome.Result is not HttpResponseMessage response)
                    return PredicateResult.False();

                var code = (int)response.StatusCode;
                return code is >= 500 or 429 or 403
                    ? PredicateResult.True()
                    : PredicateResult.False();
            }
        });

        pipeline.AddTimeout(TimeSpan.FromSeconds(30));
    });

// REST (v3) — org members only
builder.Services.AddSingleton<GitHubClient>(sp =>
{
    var client = new GitHubClient(new ProductHeaderValue("GitHubInsightsPro"));
    var token = builder.Configuration["GitHub:Token"];
    if (!string.IsNullOrEmpty(token))
        client.Credentials = new Credentials(token);
    return client;
});

var frontendUrl = builder.Configuration["App:FrontendUrl"] ?? "http://localhost:5173";
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.WithOrigins(
            frontendUrl.TrimEnd('/'),
            "http://localhost:5173",
            "http://localhost:3000")
        .AllowAnyMethod()
        .AllowAnyHeader()
        .AllowCredentials();
    });
});

var app = builder.Build();

// Ensure schema exists (Neon pooler often skips EnsureCreated DDL — create tables if missing)
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<InsightsDbContext>();
    await db.Database.EnsureCreatedAsync();
    try
    {
        _ = await db.TrackedProfiles.AsNoTracking().Take(1).ToListAsync();
    }
    catch
    {
        var creator = db.Database.GetService<IRelationalDatabaseCreator>();
        await creator.CreateTablesAsync();
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();
app.UseRateLimiter();
app.MapAppHealthChecks();

async Task<T?> GetOrFetchAsync<T>(
    IDatabase cache,
    string cacheKey,
    Func<Task<T>> fetchFunc,
    TimeSpan? expiration = null)
{
    using var activity = Telemetry.StartRedis("get_or_fetch", cacheKey);
    try
    {
        using (Telemetry.StartRedis("get", cacheKey))
        {
            var cached = await cache.StringGetAsync(cacheKey);
            if (!cached.IsNullOrEmpty)
            {
                activity?.SetTag("cache.hit", true);
                return JsonSerializer.Deserialize<T>(cached!);
            }
        }

        activity?.SetTag("cache.hit", false);
        var data = await fetchFunc();
        if (data != null)
        {
            using (Telemetry.StartRedis("set", cacheKey))
            {
                await cache.StringSetAsync(
                    cacheKey,
                    JsonSerializer.Serialize(data),
                    expiration ?? TimeSpan.FromMinutes(5));
            }
        }
        return data;
    }
    catch (Exception ex)
    {
        activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
        throw;
    }
}

async Task<UserInsights?> GetCachedUserInsights(
    string username,
    GitHubGraphQLService github,
    IDatabase cache,
    SnapshotService? snapshots = null)
{
    var insights = await GetOrFetchAsync(cache, $"user-gql:{username}",
        () => github.GetUserInsightsAsync(username),
        TimeSpan.FromMinutes(10));

    if (insights is not null && snapshots is not null)
    {
        try { await snapshots.CaptureUserAsync(insights); }
        catch { /* non-blocking analytics write */ }
    }

    return insights;
}

async Task<OrgInsights?> GetCachedOrgInsights(
    string org,
    GitHubGraphQLService github,
    IDatabase cache,
    SnapshotService? snapshots = null)
{
    var insights = await GetOrFetchAsync(cache, $"org-gql:{org}",
        () => github.GetOrgInsightsAsync(org),
        TimeSpan.FromMinutes(10));

    if (insights is not null && snapshots is not null)
    {
        try { await snapshots.CaptureOrgAsync(insights); }
        catch { /* non-blocking analytics write */ }
    }

    return insights;
}

// Neon URI / messy env paste → valid Npgsql connection string (escapes ; = in passwords)
static string NormalizePostgresConnection(string connection)
{
    connection = connection.Trim().Trim('"').Trim('\'');

    if (connection.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
        connection.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
    {
        var uri = new Uri(connection);
        var userInfo = uri.UserInfo.Split(':', 2);
        var user = Uri.UnescapeDataString(userInfo[0]);
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";
        var database = uri.AbsolutePath.Trim('/').Split('?')[0];
        if (string.IsNullOrEmpty(database))
            database = "neondb";

        var sslMode = SslMode.Require;
        foreach (var part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=', 2);
            if (kv[0].Equals("sslmode", StringComparison.OrdinalIgnoreCase))
            {
                var v = kv.Length > 1 ? kv[1] : "require";
                sslMode = v.ToLowerInvariant() switch
                {
                    "disable" => SslMode.Disable,
                    "prefer" => SslMode.Prefer,
                    "verify-ca" => SslMode.VerifyCA,
                    "verify-full" => SslMode.VerifyFull,
                    _ => SslMode.Require
                };
            }
        }

        return new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort ? 5432 : uri.Port,
            Database = database,
            Username = user,
            Password = password,
            SslMode = sslMode,
            TrustServerCertificate = true
        }.ConnectionString;
    }

    // Keyword form from Neon/.NET — rebuild so values are escaped; strip accidental junk
    try
    {
        var b = new NpgsqlConnectionStringBuilder(connection)
        {
            TrustServerCertificate = true
        };
        if (b.SslMode == SslMode.Disable)
            b.SslMode = SslMode.Require;
        return b.ConnectionString;
    }
    catch (ArgumentException ex)
    {
        throw new InvalidOperationException(
            "ConnectionStrings__Postgres is invalid for Npgsql. In Neon copy the connection string " +
            "as URI (postgresql://…) or .NET parameters (Host=…;Username=…;Password=…;Database=…;SSL Mode=Require). " +
            "In Render paste without quotes. If the password contains ';' or '=', prefer the URI form.",
            ex);
    }
}

// Render Key Value → redis://…; StackExchange.Redis wants host:port,password=…
static string NormalizeRedisConnection(string connection)
{
    if (!connection.StartsWith("redis://", StringComparison.OrdinalIgnoreCase) &&
        !connection.StartsWith("rediss://", StringComparison.OrdinalIgnoreCase))
        return connection;

    var uri = new Uri(connection);
    var parts = new List<string> { $"{uri.Host}:{(uri.Port > 0 ? uri.Port : 6379)}" };
    if (!string.IsNullOrEmpty(uri.UserInfo))
    {
        var userPass = uri.UserInfo.Split(':', 2);
        var password = userPass.Length == 2 ? Uri.UnescapeDataString(userPass[1]) : Uri.UnescapeDataString(userPass[0]);
        if (!string.IsNullOrEmpty(password))
            parts.Add($"password={password}");
    }
    if (connection.StartsWith("rediss://", StringComparison.OrdinalIgnoreCase))
        parts.Add("ssl=true");
    return string.Join(',', parts);
}

static bool IsBrokenCircuit(Exception ex) =>
    ex is BrokenCircuitException || ex.InnerException is BrokenCircuitException;

static IResult MapGitHubError(Exception ex, string entity, string name)
{
    if (ex is GitHubNotFoundException)
        return Results.NotFound(new { error = $"{entity} '{name}' not found", code = "not_found" });

    if (ex is GitHubRateLimitException rl)
    {
        var payload = new
        {
            error = "GitHub API rate limit exceeded",
            code = "rate_limit",
            resetUnix = rl.ResetUnix,
            resetAt = rl.ResetAt,
            secondsUntilReset = rl.SecondsUntilReset,
            remaining = rl.Remaining,
            limit = rl.Limit,
            message = rl.SecondsUntilReset is int s
                ? $"Rate limit exceeded. Resets in {s} seconds."
                : "Rate limit exceeded. Try again later or sign in with GitHub for a higher quota."
        };
        return Results.Json(payload, statusCode: 429);
    }

    if (IsBrokenCircuit(ex))
        return Results.Json(
            new { error = "GitHub API temporarily unavailable (circuit open). Retry shortly.", code = "circuit_open" },
            statusCode: 503);

    if (ex is UnauthorizedAccessException u)
        return Results.Json(new { error = u.Message, code = "unauthorized" }, statusCode: 401);

    if (ex is InvalidOperationException i &&
        (i.Message.Contains("authentication required", StringComparison.OrdinalIgnoreCase)
         || i.Message.Contains("GITHUB_TOKEN", StringComparison.OrdinalIgnoreCase)
         || i.Message.Contains("personal access token", StringComparison.OrdinalIgnoreCase)))
        return Results.Json(new { error = i.Message, code = "auth_required" }, statusCode: 503);

    // Unexpected errors → Sentry (when DSN configured)
    SentrySdk.CaptureException(ex);
    return Results.Problem(detail: ex.Message);
}

// =============================================================================
// AUTH (GitHub OAuth — per-user 5,000 req/hour)
// =============================================================================
app.MapGet("/api/auth/github", (IConfiguration config) =>
{
    var frontend = (config["App:FrontendUrl"] ?? "http://localhost:5173").TrimEnd('/');
    var clientId = config["GitHub:ClientId"];
    if (string.IsNullOrWhiteSpace(clientId))
        return Results.Redirect($"{frontend}/?auth=oauth_not_configured");

    var redirectUri = config["GitHub:RedirectUri"] ?? "http://localhost:5000/api/auth/callback";
    var scope = "read:user public_repo";
    var url =
        "https://github.com/login/oauth/authorize"
        + $"?client_id={Uri.EscapeDataString(clientId)}"
        + $"&redirect_uri={Uri.EscapeDataString(redirectUri)}"
        + $"&scope={Uri.EscapeDataString(scope)}"
        + "&allow_signup=true";
    return Results.Redirect(url);
});

app.MapGet("/api/auth/callback", async (
    string? code,
    IConfiguration config,
    IHttpClientFactory httpFactory) =>
{
    var frontend = (config["App:FrontendUrl"] ?? "http://localhost:5173").TrimEnd('/');
    if (string.IsNullOrWhiteSpace(code))
        return Results.Redirect($"{frontend}/?auth=error");

    var clientId = config["GitHub:ClientId"];
    var clientSecret = config["GitHub:ClientSecret"];
    if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
        return Results.Redirect($"{frontend}/?auth=oauth_not_configured");

    var http = httpFactory.CreateClient("github-oauth");
    using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, "https://github.com/login/oauth/access_token");
    tokenRequest.Headers.Accept.ParseAdd("application/json");
    tokenRequest.Content = new FormUrlEncodedContent(new Dictionary<string, string>
    {
        ["client_id"] = clientId,
        ["client_secret"] = clientSecret,
        ["code"] = code
    });

    using var tokenResponse = await http.SendAsync(tokenRequest);
    var tokenJson = await tokenResponse.Content.ReadAsStringAsync();
    if (!tokenResponse.IsSuccessStatusCode)
        return Results.Redirect($"{frontend}/?auth=error");

    using var doc = JsonDocument.Parse(tokenJson);
    if (!doc.RootElement.TryGetProperty("access_token", out var accessTokenEl))
        return Results.Redirect($"{frontend}/?auth=error");

    var accessToken = accessTokenEl.GetString();
    if (string.IsNullOrWhiteSpace(accessToken))
        return Results.Redirect($"{frontend}/?auth=error");

    return Results.Redirect($"{frontend}/auth/callback#token={Uri.EscapeDataString(accessToken)}");
});

app.MapGet("/api/auth/me", async (IGitHubTokenAccessor tokens, IHttpClientFactory httpFactory) =>
{
    var token = tokens.GetUserToken();
    if (string.IsNullOrWhiteSpace(token))
        return Results.Json(new { authenticated = false }, statusCode: 401);

    var http = httpFactory.CreateClient("github-oauth");
    using var req = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/user");
    req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
    req.Headers.UserAgent.ParseAdd("GitHubInsightsPro");
    req.Headers.Accept.ParseAdd("application/vnd.github+json");

    using var res = await http.SendAsync(req);
    if (!res.IsSuccessStatusCode)
        return Results.Json(new { authenticated = false, error = "Invalid token" }, statusCode: 401);

    var json = await res.Content.ReadAsStringAsync();
    using var doc = JsonDocument.Parse(json);
    var root = doc.RootElement;
    return Results.Ok(new
    {
        authenticated = true,
        login = root.GetProperty("login").GetString(),
        name = root.TryGetProperty("name", out var n) ? n.GetString() : null,
        avatarUrl = root.TryGetProperty("avatar_url", out var a) ? a.GetString() : null
    });
});

app.MapPost("/api/auth/logout", () =>
{
    // Token is stored client-side (localStorage); nothing to clear server-side for SPA flow.
    return Results.Ok(new { ok = true });
});

// =============================================================================
// WIDGETS + OG SHARE CARDS
// =============================================================================
app.MapGet("/api/widgets/user/{username}/stats.svg", async (
    string username,
    string? theme,
    GitHubGraphQLService github,
    IConnectionMultiplexer redis,
    CardRenderService cards) =>
{
    try
    {
        var insights = await GetCachedUserInsights(username, github, redis.GetDatabase());
        if (insights is null)
            return Results.NotFound(new { error = $"User '{username}' not found" });
        var svg = cards.RenderStatsWidget(insights, theme ?? "light");
        return Results.Content(svg, "image/svg+xml; charset=utf-8");
    }
    catch (Exception ex) { return MapGitHubError(ex, "User", username); }
}).RequireRateLimiting("github-api");

app.MapGet("/api/widgets/user/{username}/languages.svg", async (
    string username,
    string? theme,
    GitHubGraphQLService github,
    IConnectionMultiplexer redis,
    CardRenderService cards) =>
{
    try
    {
        var insights = await GetCachedUserInsights(username, github, redis.GetDatabase());
        if (insights is null)
            return Results.NotFound(new { error = $"User '{username}' not found" });
        var svg = cards.RenderLanguagesWidget(insights, theme ?? "light");
        return Results.Content(svg, "image/svg+xml; charset=utf-8");
    }
    catch (Exception ex) { return MapGitHubError(ex, "User", username); }
}).RequireRateLimiting("github-api");

app.MapGet("/api/og/user/{username}.svg", async (
    string username,
    GitHubGraphQLService github,
    IConnectionMultiplexer redis,
    CardRenderService cards) =>
{
    try
    {
        var insights = await GetCachedUserInsights(username, github, redis.GetDatabase());
        if (insights is null)
            return Results.NotFound(new { error = $"User '{username}' not found" });
        var svg = cards.RenderOgCard(insights);
        return Results.Content(svg, "image/svg+xml; charset=utf-8");
    }
    catch (Exception ex) { return MapGitHubError(ex, "User", username); }
}).RequireRateLimiting("github-api");

// HTML share page with OG/Twitter meta (crawlers) → redirects humans to the SPA
app.MapGet("/share/user/{username}", (
    string username,
    IConfiguration config,
    CardRenderService cards) =>
{
    var frontend = config["App:FrontendUrl"] ?? "http://localhost:5173";
    var api = config["App:PublicApiUrl"] ?? "http://localhost:5000/api";
    var html = cards.RenderShareHtml(username, frontend, api);
    return Results.Content(html, "text/html; charset=utf-8");
});

// =============================================================================
// USER ENDPOINTS
// =============================================================================
app.MapGet("/api/user/{username}", async (
    string username,
    GitHubGraphQLService github,
    IConnectionMultiplexer redis,
    SnapshotService snapshots) =>
{
    try
    {
        var insights = await GetCachedUserInsights(username, github, redis.GetDatabase(), snapshots);
        if (insights is null)
            return Results.NotFound(new { error = $"User '{username}' not found" });
        return Results.Ok(insights.Profile);
    }
    catch (Exception ex) { return MapGitHubError(ex, "User", username); }
}).RequireRateLimiting("github-api");

app.MapGet("/api/user/{username}/languages", async (
    string username,
    GitHubGraphQLService github,
    IConnectionMultiplexer redis,
    SnapshotService snapshots) =>
{
    try
    {
        var insights = await GetCachedUserInsights(username, github, redis.GetDatabase(), snapshots);
        if (insights is null)
            return Results.NotFound(new { error = $"User '{username}' not found" });
        return Results.Ok(insights.Languages);
    }
    catch (Exception ex) { return MapGitHubError(ex, "User", username); }
}).RequireRateLimiting("github-api");

app.MapGet("/api/user/{username}/activity", async (
    string username,
    GitHubGraphQLService github,
    IConnectionMultiplexer redis,
    SnapshotService snapshots) =>
{
    try
    {
        var insights = await GetCachedUserInsights(username, github, redis.GetDatabase(), snapshots);
        if (insights is null)
            return Results.NotFound(new { error = $"User '{username}' not found" });
        return Results.Ok(insights.Activity);
    }
    catch (Exception ex) { return MapGitHubError(ex, "User", username); }
}).RequireRateLimiting("github-api");

app.MapGet("/api/user/{username}/stats", async (
    string username,
    GitHubGraphQLService github,
    IConnectionMultiplexer redis,
    SnapshotService snapshots) =>
{
    try
    {
        var insights = await GetCachedUserInsights(username, github, redis.GetDatabase(), snapshots);
        if (insights is null)
            return Results.NotFound(new { error = $"User '{username}' not found" });
        return Results.Ok(insights.Stats);
    }
    catch (Exception ex) { return MapGitHubError(ex, "User", username); }
}).RequireRateLimiting("github-api");

app.MapGet("/api/user/{username}/contributions", async (
    string username,
    GitHubGraphQLService github,
    IConnectionMultiplexer redis,
    SnapshotService snapshots) =>
{
    try
    {
        var insights = await GetCachedUserInsights(username, github, redis.GetDatabase(), snapshots);
        if (insights is null)
            return Results.NotFound(new { error = $"User '{username}' not found" });
        return Results.Ok(insights.Contributions);
    }
    catch (Exception ex) { return MapGitHubError(ex, "User", username); }
}).RequireRateLimiting("github-api");

app.MapGet("/api/user/{username}/trends", async (
    string username,
    SnapshotService snapshots,
    int days = 90) =>
{
    var trends = await snapshots.GetTrendsAsync(username, "user", days);
    if (trends is null)
        return Results.Ok(new
        {
            login = username,
            entityType = "user",
            days,
            metrics = Array.Empty<object>(),
            languages = Array.Empty<object>(),
            message = "No historical snapshots yet. Data accumulates as the profile is viewed or by the background job."
        });
    return Results.Ok(trends);
});

// =============================================================================
// ORGANIZATION ENDPOINTS
// =============================================================================
app.MapGet("/api/org/{org}", async (
    string org,
    GitHubGraphQLService github,
    IConnectionMultiplexer redis,
    SnapshotService snapshots) =>
{
    try
    {
        var insights = await GetCachedOrgInsights(org, github, redis.GetDatabase(), snapshots);
        if (insights is null)
            return Results.NotFound(new { error = $"Organization '{org}' not found" });
        return Results.Ok(insights.Profile);
    }
    catch (Exception ex) { return MapGitHubError(ex, "Organization", org); }
}).RequireRateLimiting("github-api");

app.MapGet("/api/org/{org}/languages", async (
    string org,
    GitHubGraphQLService github,
    IConnectionMultiplexer redis,
    SnapshotService snapshots) =>
{
    try
    {
        var insights = await GetCachedOrgInsights(org, github, redis.GetDatabase(), snapshots);
        if (insights is null)
            return Results.NotFound(new { error = $"Organization '{org}' not found" });
        return Results.Ok(insights.Languages);
    }
    catch (Exception ex) { return MapGitHubError(ex, "Organization", org); }
}).RequireRateLimiting("github-api");

app.MapGet("/api/org/{org}/stats", async (
    string org,
    GitHubGraphQLService github,
    IConnectionMultiplexer redis,
    SnapshotService snapshots) =>
{
    try
    {
        var insights = await GetCachedOrgInsights(org, github, redis.GetDatabase(), snapshots);
        if (insights is null)
            return Results.NotFound(new { error = $"Organization '{org}' not found" });
        return Results.Ok(insights.Stats);
    }
    catch (Exception ex) { return MapGitHubError(ex, "Organization", org); }
}).RequireRateLimiting("github-api");

app.MapGet("/api/org/{org}/trends", async (
    string org,
    SnapshotService snapshots,
    int days = 90) =>
{
    var trends = await snapshots.GetTrendsAsync(org, "org", days);
    if (trends is null)
        return Results.Ok(new
        {
            login = org,
            entityType = "org",
            days,
            metrics = Array.Empty<object>(),
            languages = Array.Empty<object>(),
            message = "No historical snapshots yet."
        });
    return Results.Ok(trends);
});

app.MapGet("/api/org/{org}/members", async (string org, GitHubClient github, IConnectionMultiplexer redis) =>
{
    var cache = redis.GetDatabase();
    var cacheKey = $"org-members:{org}";
    try
    {
        var members = await GetOrFetchAsync(cache, cacheKey, async () =>
        {
            var publicMembers = await github.Organization.Member.GetAllPublic(org);
            var detailed = new List<object>();
            foreach (var member in publicMembers.Take(30))
            {
                try
                {
                    var user = await github.User.Get(member.Login);
                    detailed.Add(new
                    {
                        Username = user.Login,
                        Name = user.Name,
                        AvatarUrl = user.AvatarUrl,
                        Bio = user.Bio,
                        PublicRepos = user.PublicRepos,
                        Followers = user.Followers,
                        HtmlUrl = user.HtmlUrl
                    });
                }
                catch { }
            }
            return detailed;
        }, TimeSpan.FromMinutes(30));
        return Results.Ok(members);
    }
    catch (NotFoundException) { return Results.NotFound(new { error = $"Organization '{org}' not found" }); }
    catch (Exception ex) { return Results.Problem(detail: ex.Message); }
}).RequireRateLimiting("github-api");

app.Run();
