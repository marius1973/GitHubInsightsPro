using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GitHubInsightsPro.Observability;

namespace GitHubInsightsPro.Services;

public sealed class GitHubGraphQLService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _http;
    private readonly GitHubETagStore _etagStore;
    private readonly IGitHubTokenAccessor _tokens;
    private readonly ILogger<GitHubGraphQLService> _logger;
    private readonly string? _fallbackToken;

    public GitHubGraphQLService(
        HttpClient http,
        GitHubETagStore etagStore,
        IGitHubTokenAccessor tokens,
        IConfiguration config,
        ILogger<GitHubGraphQLService> logger)
    {
        _http = http;
        _etagStore = etagStore;
        _tokens = tokens;
        _logger = logger;
        _fallbackToken = config["GitHub:Token"];
        _http.BaseAddress = new Uri("https://api.github.com/");
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("GitHubInsightsPro");
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    public bool HasToken => !string.IsNullOrWhiteSpace(_tokens.GetToken())
                            || !string.IsNullOrWhiteSpace(_fallbackToken);

    public async Task<UserInsights?> GetUserInsightsAsync(string username, CancellationToken ct = default)
    {
        EnsureToken();

        var to = DateTime.UtcNow;
        var from = to.AddYears(-1);

        var first = await ExecuteAsync<UserPageData>(UserFirstPageQuery, new
        {
            login = username,
            from = from.ToString("o"),
            to = to.ToString("o")
        }, ct);

        if (first.User is null)
            return null;

        var user = first.User;
        var repos = new List<RepoNode>();
        if (user.Repositories?.Nodes is { Count: > 0 })
            repos.AddRange(user.Repositories.Nodes.Where(n => n is not null)!);

        var cursor = user.Repositories?.PageInfo?.EndCursor;
        var hasNext = user.Repositories?.PageInfo?.HasNextPage == true;

        while (hasNext && repos.Count < 500)
        {
            var page = await ExecuteAsync<UserReposPageData>(UserReposPageQuery, new
            {
                login = username,
                cursor
            }, ct);

            var connection = page.User?.Repositories;
            if (connection?.Nodes is { Count: > 0 })
                repos.AddRange(connection.Nodes.Where(n => n is not null)!);

            hasNext = connection?.PageInfo?.HasNextPage == true;
            cursor = connection?.PageInfo?.EndCursor;
        }

        return BuildInsights(user, repos);
    }

    public async Task<OrgInsights?> GetOrgInsightsAsync(string org, CancellationToken ct = default)
    {
        EnsureToken();

        var first = await ExecuteAsync<OrgPageData>(OrgFirstPageQuery, new { login = org }, ct);
        if (first.Organization is null)
            return null;

        var organization = first.Organization;
        var repos = new List<RepoNode>();
        if (organization.Repositories?.Nodes is { Count: > 0 })
            repos.AddRange(organization.Repositories.Nodes.Where(n => n is not null)!);

        var cursor = organization.Repositories?.PageInfo?.EndCursor;
        var hasNext = organization.Repositories?.PageInfo?.HasNextPage == true;

        while (hasNext && repos.Count < 500)
        {
            var page = await ExecuteAsync<OrgPageData>(OrgReposPageQuery, new
            {
                login = org,
                cursor
            }, ct);

            var connection = page.Organization?.Repositories;
            if (connection?.Nodes is { Count: > 0 })
                repos.AddRange(connection.Nodes.Where(n => n is not null)!);

            hasNext = connection?.PageInfo?.HasNextPage == true;
            cursor = connection?.PageInfo?.EndCursor;
        }

        var languageBytes = AggregateLanguages(repos.Where(r => !r.IsFork && !r.IsArchived));
        var total = (double)languageBytes.Values.Sum();

        return new OrgInsights
        {
            Profile = new OrgProfileDto
            {
                Login = organization.Login,
                Name = organization.Name,
                AvatarUrl = organization.AvatarUrl,
                Description = organization.Description,
                Blog = organization.WebsiteUrl,
                Location = organization.Location,
                Email = organization.Email,
                PublicRepos = organization.Repositories?.TotalCount ?? repos.Count,
                Followers = 0,
                Following = 0,
                CreatedAt = organization.CreatedAt,
                HtmlUrl = organization.Url,
                TotalStars = repos.Sum(r => r.StargazerCount),
                TotalForks = repos.Sum(r => r.ForkCount),
                TotalOpenIssues = repos.Sum(r => r.Issues?.TotalCount ?? 0),
                RepoCount = repos.Count,
                Repositories = repos
                    .OrderByDescending(r => r.StargazerCount)
                    .Take(200)
                    .Select(MapRepo)
                    .ToList()
            },
            Languages = total == 0
                ? []
                : languageBytes
                    .Select(l => new LanguageStat(l.Key, l.Value, Math.Round(l.Value / total * 100, 2)))
                    .OrderByDescending(l => l.Bytes)
                    .ToList(),
            Stats = new OrgStatsDto
            {
                TotalRepos = repos.Count,
                ActiveRepos = repos.Count(r => !r.IsFork && !r.IsArchived),
                ArchivedRepos = repos.Count(r => !r.IsFork && r.IsArchived),
                ForkedRepos = repos.Count(r => r.IsFork),
                TotalStars = repos.Sum(r => r.StargazerCount),
                TotalForks = repos.Sum(r => r.ForkCount),
                TotalOpenIssues = repos.Sum(r => r.Issues?.TotalCount ?? 0),
                AvgStarsPerRepo = repos.Count > 0 ? Math.Round(repos.Average(r => r.StargazerCount), 1) : 0,
                LanguagesCount = repos.Select(r => r.PrimaryLanguage?.Name).Where(l => l != null).Distinct().Count(),
                MostStarredRepo = repos.OrderByDescending(r => r.StargazerCount).FirstOrDefault()?.Name,
                MostForkedRepo = repos.OrderByDescending(r => r.ForkCount).FirstOrDefault()?.Name,
                MostRecentRepo = repos.OrderByDescending(r => r.UpdatedAt).FirstOrDefault()?.Name,
                OldestRepo = repos.OrderBy(r => r.CreatedAt).FirstOrDefault()?.Name,
                ReposCreatedLastYear = repos.Count(r => r.CreatedAt > DateTimeOffset.UtcNow.AddYears(-1))
            }
        };
    }

    private static UserInsights BuildInsights(GqlUser user, List<RepoNode> repos)
    {
        var languageBytes = AggregateLanguages(repos.Where(r => !r.IsFork));
        var totalLangBytes = (double)languageBytes.Values.Sum();

        var days = user.ContributionsCollection?.ContributionCalendar?.Weeks?
            .SelectMany(w => w.ContributionDays ?? [])
            .Select(d => new ContributionDay(d.Date, d.ContributionCount, d.Color, d.Weekday))
            .OrderBy(d => d.Date)
            .ToList() ?? [];

        // Full calendar year so /activity can chart real daily contribution counts
        var activity = days
            .Select(d => new ActivityPoint(d.Date, d.Count))
            .ToList();

        var contrib = user.ContributionsCollection;

        return new UserInsights
        {
            Profile = new UserProfileDto
            {
                Username = user.Login,
                Name = user.Name,
                AvatarUrl = user.AvatarUrl,
                Bio = user.Bio,
                Company = user.Company,
                Location = user.Location,
                Email = user.Email,
                Blog = user.WebsiteUrl,
                PublicRepos = user.Repositories?.TotalCount ?? repos.Count,
                Followers = user.Followers?.TotalCount ?? 0,
                Following = user.Following?.TotalCount ?? 0,
                CreatedAt = user.CreatedAt,
                UpdatedAt = user.UpdatedAt,
                TotalStars = repos.Sum(r => r.StargazerCount),
                TotalForks = repos.Sum(r => r.ForkCount),
                TotalSize = repos.Sum(r => r.DiskUsage),
                Repositories = repos
                    .OrderByDescending(r => r.StargazerCount)
                    .Take(200)
                    .Select(MapRepo)
                    .ToList()
            },
            Languages = totalLangBytes == 0
                ? []
                : languageBytes
                    .Select(l => new LanguageStat(l.Key, l.Value, Math.Round(l.Value / totalLangBytes * 100, 2)))
                    .OrderByDescending(l => l.Bytes)
                    .ToList(),
            Activity = activity,
            Contributions = new ContributionsPayload(
                contrib?.ContributionCalendar?.TotalContributions ?? days.Sum(d => d.Count),
                days),
            Stats = new UserStatsDto
            {
                TotalCommits = contrib?.TotalCommitContributions ?? days.Sum(d => d.Count),
                TotalPRs = contrib?.TotalPullRequestContributions ?? 0,
                TotalIssues = contrib?.TotalIssueContributions ?? 0,
                CurrentStreak = CalculateStreak(days),
                TotalStars = repos.Sum(r => r.StargazerCount),
                TotalForks = repos.Sum(r => r.ForkCount),
                MostStarredRepo = repos.OrderByDescending(r => r.StargazerCount).FirstOrDefault()?.Name,
                LanguagesCount = repos.Select(r => r.PrimaryLanguage?.Name).Where(l => l != null).Distinct().Count()
            }
        };
    }

    private static RepositoryDto MapRepo(RepoNode r) => new()
    {
        Id = r.DatabaseId,
        Name = r.Name,
        FullName = r.NameWithOwner,
        Description = r.Description,
        StargazersCount = r.StargazerCount,
        ForksCount = r.ForkCount,
        Language = r.PrimaryLanguage?.Name,
        Size = r.DiskUsage,
        OpenIssuesCount = r.Issues?.TotalCount ?? 0,
        UpdatedAt = r.UpdatedAt,
        CreatedAt = r.CreatedAt,
        HtmlUrl = r.Url,
        Homepage = r.HomepageUrl,
        Topics = r.RepositoryTopics?.Nodes?
            .Select(t => t.Topic?.Name)
            .Where(n => n != null)
            .Cast<string>()
            .ToList() ?? [],
        Private = r.IsPrivate,
        Fork = r.IsFork,
        Archived = r.IsArchived
    };

    private static Dictionary<string, long> AggregateLanguages(IEnumerable<RepoNode> repos)
    {
        var languageBytes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var repo in repos)
        {
            if (repo.Languages?.Edges is null) continue;
            foreach (var edge in repo.Languages.Edges)
            {
                var name = edge.Node?.Name;
                if (string.IsNullOrEmpty(name)) continue;
                languageBytes[name] = languageBytes.GetValueOrDefault(name) + edge.Size;
            }
        }
        return languageBytes;
    }

    private static int CalculateStreak(IReadOnlyList<ContributionDay> days)
    {
        if (days.Count == 0) return 0;

        var byDate = days
            .Where(d => d.Count > 0)
            .Select(d => DateOnly.Parse(d.Date))
            .ToHashSet();

        var expected = DateOnly.FromDateTime(DateTime.UtcNow);
        if (!byDate.Contains(expected))
            expected = expected.AddDays(-1);

        var streak = 0;
        while (byDate.Contains(expected))
        {
            streak++;
            expected = expected.AddDays(-1);
        }
        return streak;
    }

    private string ResolveToken()
    {
        var token = _tokens.GetToken() ?? _fallbackToken;
        if (string.IsNullOrWhiteSpace(token)
            || token is "your_github_token_here" or "ghp_your_token_here" or "your_token_here")
            throw new InvalidOperationException(
                "GITHUB_TOKEN is missing or still the placeholder in .env. " +
                "Set a real Personal Access Token and recreate the backend container " +
                "(docker compose up -d --force-recreate backend). " +
                "Optional: configure GitHub OAuth to Sign in instead.");
        return token;
    }

    private void EnsureToken() => _ = ResolveToken();

    private async Task<T> ExecuteAsync<T>(string query, object variables, CancellationToken ct)
    {
        using var activity = Telemetry.StartGitHubGraphql(typeof(T).Name);
        try
        {
            var token = ResolveToken();
            var payload = JsonSerializer.Serialize(new { query, variables }, JsonOptions);
            var cacheKey = GitHubETagStore.KeyForPayload(payload + "|" + token[..Math.Min(8, token.Length)]);
            var (cachedEtag, cachedBody) = await _etagStore.GetAsync(cacheKey);

            using var request = new HttpRequestMessage(HttpMethod.Post, "graphql")
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (!string.IsNullOrEmpty(cachedEtag))
            {
                request.Headers.TryAddWithoutValidation("If-None-Match", cachedEtag);
                activity?.SetTag("http.etag.sent", true);
            }

            var sw = Stopwatch.StartNew();
            using var response = await _http.SendAsync(request, ct);
            sw.Stop();
            activity?.SetTag("http.status_code", (int)response.StatusCode);
            activity?.SetTag("github.duration_ms", sw.ElapsedMilliseconds);

            var rate = ReadRateLimit(response);
            if (rate.Remaining is int rem)
                activity?.SetTag("github.rate_limit.remaining", rem);

            // 304 Not Modified — reuse Redis body; GitHub does not charge primary rate limit
            if (response.StatusCode == HttpStatusCode.NotModified)
            {
                if (string.IsNullOrEmpty(cachedBody))
                    throw new InvalidOperationException("Received 304 but no cached GraphQL body was available.");

                activity?.SetTag("github.cache", "etag-304");
                _logger.LogDebug("GitHub GraphQL 304 for {Key} — served from ETag cache", cacheKey);
                return ParseGraphQlResponse<T>(cachedBody);
            }

            var body = await response.Content.ReadAsStringAsync(ct);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw new UnauthorizedAccessException("GitHub token is invalid or missing required scopes.");

            if (response.StatusCode == HttpStatusCode.Forbidden
                && (body.Contains("rate limit", StringComparison.OrdinalIgnoreCase)
                    || body.Contains("secondary rate limit", StringComparison.OrdinalIgnoreCase)
                    || body.Contains("abuse detection", StringComparison.OrdinalIgnoreCase)))
                throw new GitHubRateLimitException(rate.ResetUnix, rate.Remaining, rate.Limit);

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                throw new GitHubRateLimitException(rate.ResetUnix, rate.Remaining, rate.Limit);

            response.EnsureSuccessStatusCode();

            var etag = response.Headers.ETag?.Tag;
            if (!string.IsNullOrEmpty(etag))
                await _etagStore.SetAsync(cacheKey, etag, body);

            activity?.SetTag("github.cache", "miss");
            return ParseGraphQlResponse<T>(body);
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            throw;
        }
    }

    private static (long? ResetUnix, int? Remaining, int? Limit) ReadRateLimit(HttpResponseMessage response)
    {
        long? reset = null;
        int? remaining = null;
        int? limit = null;

        if (response.Headers.TryGetValues("X-RateLimit-Reset", out var resetVals)
            && long.TryParse(resetVals.FirstOrDefault(), out var r))
            reset = r;
        if (response.Headers.TryGetValues("X-RateLimit-Remaining", out var remVals)
            && int.TryParse(remVals.FirstOrDefault(), out var rem))
            remaining = rem;
        if (response.Headers.TryGetValues("X-RateLimit-Limit", out var limVals)
            && int.TryParse(limVals.FirstOrDefault(), out var lim))
            limit = lim;

        return (reset, remaining, limit);
    }

    private static T ParseGraphQlResponse<T>(string body)
    {
        var envelope = JsonSerializer.Deserialize<GraphQlResponse<T>>(body, JsonOptions)
            ?? throw new InvalidOperationException("Empty GraphQL response.");

        if (envelope.Errors is { Count: > 0 })
        {
            var message = string.Join("; ", envelope.Errors.Select(e => e.Message));
            if (message.Contains("Could not resolve to a User", StringComparison.OrdinalIgnoreCase)
                || message.Contains("Could not resolve to an Organization", StringComparison.OrdinalIgnoreCase))
                throw new GitHubNotFoundException(message);
            if (message.Contains("API rate limit", StringComparison.OrdinalIgnoreCase))
                throw new GitHubRateLimitException();
            throw new InvalidOperationException(message);
        }

        if (envelope.Data is null)
            throw new InvalidOperationException("GraphQL response contained no data.");

        return envelope.Data;
    }

    private const string RepoFields = """
        databaseId
        name
        nameWithOwner
        description
        stargazerCount
        forkCount
        diskUsage
        updatedAt
        createdAt
        url
        homepageUrl
        isPrivate
        isFork
        isArchived
        primaryLanguage { name }
        issues(states: OPEN) { totalCount }
        repositoryTopics(first: 10) {
          nodes { topic { name } }
        }
        languages(first: 10, orderBy: { field: SIZE, direction: DESC }) {
          edges {
            size
            node { name }
          }
        }
        """;

    private static readonly string UserFirstPageQuery = $$"""
        query($login: String!, $from: DateTime!, $to: DateTime!) {
          user(login: $login) {
            login
            name
            avatarUrl
            bio
            company
            location
            email
            websiteUrl
            createdAt
            updatedAt
            followers { totalCount }
            following { totalCount }
            contributionsCollection(from: $from, to: $to) {
              totalCommitContributions
              totalPullRequestContributions
              totalIssueContributions
              contributionCalendar {
                totalContributions
                weeks {
                  contributionDays {
                    date
                    contributionCount
                    color
                    weekday
                  }
                }
              }
            }
            repositories(
              first: 100
              privacy: PUBLIC
              ownerAffiliations: OWNER
              orderBy: { field: STARGAZERS, direction: DESC }
            ) {
              totalCount
              pageInfo { hasNextPage endCursor }
              nodes {
                {{RepoFields}}
              }
            }
          }
        }
        """;

    private static readonly string UserReposPageQuery = $$"""
        query($login: String!, $cursor: String!) {
          user(login: $login) {
            repositories(
              first: 100
              after: $cursor
              privacy: PUBLIC
              ownerAffiliations: OWNER
              orderBy: { field: STARGAZERS, direction: DESC }
            ) {
              totalCount
              pageInfo { hasNextPage endCursor }
              nodes {
                {{RepoFields}}
              }
            }
          }
        }
        """;

    private static readonly string OrgFirstPageQuery = $$"""
        query($login: String!) {
          organization(login: $login) {
            login
            name
            avatarUrl
            description
            websiteUrl
            location
            email
            createdAt
            url
            repositories(
              first: 100
              privacy: PUBLIC
              orderBy: { field: STARGAZERS, direction: DESC }
            ) {
              totalCount
              pageInfo { hasNextPage endCursor }
              nodes {
                {{RepoFields}}
              }
            }
          }
        }
        """;

    private static readonly string OrgReposPageQuery = $$"""
        query($login: String!, $cursor: String!) {
          organization(login: $login) {
            repositories(
              first: 100
              after: $cursor
              privacy: PUBLIC
              orderBy: { field: STARGAZERS, direction: DESC }
            ) {
              totalCount
              pageInfo { hasNextPage endCursor }
              nodes {
                {{RepoFields}}
              }
            }
          }
        }
        """;
}

public sealed class GitHubNotFoundException : Exception
{
    public GitHubNotFoundException(string message) : base(message) { }
}

public sealed class GitHubRateLimitException : Exception
{
    public long? ResetUnix { get; }
    public int? Remaining { get; }
    public int? Limit { get; }

    public GitHubRateLimitException(long? resetUnix = null, int? remaining = null, int? limit = null)
        : base("GitHub API rate limit exceeded.")
    {
        ResetUnix = resetUnix;
        Remaining = remaining;
        Limit = limit;
    }

    public DateTimeOffset? ResetAt =>
        ResetUnix is long unix
            ? DateTimeOffset.FromUnixTimeSeconds(unix)
            : null;

    public int? SecondsUntilReset =>
        ResetAt is DateTimeOffset at
            ? Math.Max(0, (int)(at - DateTimeOffset.UtcNow).TotalSeconds)
            : null;
}

public sealed record LanguageStat(string Language, long Bytes, double Percentage);
public sealed record ContributionDay(string Date, int Count, string? Color, int Weekday);
public sealed record ContributionsPayload(int TotalContributions, List<ContributionDay> Days);
public sealed record ActivityPoint(string Date, int Count);

public sealed class UserInsights
{
    public UserProfileDto Profile { get; init; } = new();
    public List<LanguageStat> Languages { get; init; } = [];
    public List<ActivityPoint> Activity { get; init; } = [];
    public ContributionsPayload Contributions { get; init; } = new(0, []);
    public UserStatsDto Stats { get; init; } = new();
}

public sealed class OrgInsights
{
    public OrgProfileDto Profile { get; init; } = new();
    public List<LanguageStat> Languages { get; init; } = [];
    public OrgStatsDto Stats { get; init; } = new();
}

public sealed class UserProfileDto
{
    public string Username { get; set; } = "";
    public string? Name { get; set; }
    public string AvatarUrl { get; set; } = "";
    public string? Bio { get; set; }
    public string? Company { get; set; }
    public string? Location { get; set; }
    public string? Email { get; set; }
    public string? Blog { get; set; }
    public int PublicRepos { get; set; }
    public int Followers { get; set; }
    public int Following { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public int TotalStars { get; set; }
    public int TotalForks { get; set; }
    public int TotalSize { get; set; }
    public List<RepositoryDto> Repositories { get; set; } = [];
}

public sealed class UserStatsDto
{
    public int TotalCommits { get; set; }
    public int TotalPRs { get; set; }
    public int TotalIssues { get; set; }
    public int CurrentStreak { get; set; }
    public int TotalStars { get; set; }
    public int TotalForks { get; set; }
    public string? MostStarredRepo { get; set; }
    public int LanguagesCount { get; set; }
}

public sealed class OrgProfileDto
{
    public string Login { get; set; } = "";
    public string? Name { get; set; }
    public string AvatarUrl { get; set; } = "";
    public string? Description { get; set; }
    public string? Blog { get; set; }
    public string? Location { get; set; }
    public string? Email { get; set; }
    public int PublicRepos { get; set; }
    public int Followers { get; set; }
    public int Following { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string HtmlUrl { get; set; } = "";
    public int TotalStars { get; set; }
    public int TotalForks { get; set; }
    public int TotalOpenIssues { get; set; }
    public int RepoCount { get; set; }
    public List<RepositoryDto> Repositories { get; set; } = [];
}

public sealed class OrgStatsDto
{
    public int TotalRepos { get; set; }
    public int ActiveRepos { get; set; }
    public int ArchivedRepos { get; set; }
    public int ForkedRepos { get; set; }
    public int TotalStars { get; set; }
    public int TotalForks { get; set; }
    public int TotalOpenIssues { get; set; }
    public double AvgStarsPerRepo { get; set; }
    public int LanguagesCount { get; set; }
    public string? MostStarredRepo { get; set; }
    public string? MostForkedRepo { get; set; }
    public string? MostRecentRepo { get; set; }
    public string? OldestRepo { get; set; }
    public int ReposCreatedLastYear { get; set; }
}

public sealed class RepositoryDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Description { get; set; }
    public int StargazersCount { get; set; }
    public int ForksCount { get; set; }
    public string? Language { get; set; }
    public int Size { get; set; }
    public int OpenIssuesCount { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string HtmlUrl { get; set; } = "";
    public string? Homepage { get; set; }
    public List<string> Topics { get; set; } = [];
    public bool Private { get; set; }
    public bool Fork { get; set; }
    public bool Archived { get; set; }
}

sealed class GraphQlResponse<T>
{
    public T? Data { get; set; }
    public List<GraphQlError>? Errors { get; set; }
}

sealed class GraphQlError
{
    public string Message { get; set; } = "";
}

sealed class UserPageData
{
    public GqlUser? User { get; set; }
}

sealed class UserReposPageData
{
    public GqlUser? User { get; set; }
}

sealed class OrgPageData
{
    public GqlOrg? Organization { get; set; }
}

sealed class GqlUser
{
    public string Login { get; set; } = "";
    public string? Name { get; set; }
    public string AvatarUrl { get; set; } = "";
    public string? Bio { get; set; }
    public string? Company { get; set; }
    public string? Location { get; set; }
    public string? Email { get; set; }
    public string? WebsiteUrl { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public CountNode? Followers { get; set; }
    public CountNode? Following { get; set; }
    public ContributionsCollectionNode? ContributionsCollection { get; set; }
    public RepoConnection? Repositories { get; set; }
}

sealed class GqlOrg
{
    public string Login { get; set; } = "";
    public string? Name { get; set; }
    public string AvatarUrl { get; set; } = "";
    public string? Description { get; set; }
    public string? WebsiteUrl { get; set; }
    public string? Location { get; set; }
    public string? Email { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string Url { get; set; } = "";
    public RepoConnection? Repositories { get; set; }
}

sealed class CountNode
{
    public int TotalCount { get; set; }
}

sealed class ContributionsCollectionNode
{
    public int TotalCommitContributions { get; set; }
    public int TotalPullRequestContributions { get; set; }
    public int TotalIssueContributions { get; set; }
    public ContributionCalendarNode? ContributionCalendar { get; set; }
}

sealed class ContributionCalendarNode
{
    public int TotalContributions { get; set; }
    public List<ContributionWeekNode>? Weeks { get; set; }
}

sealed class ContributionWeekNode
{
    public List<ContributionDayNode>? ContributionDays { get; set; }
}

sealed class ContributionDayNode
{
    public string Date { get; set; } = "";
    public int ContributionCount { get; set; }
    public string? Color { get; set; }
    public int Weekday { get; set; }
}

sealed class RepoConnection
{
    public int TotalCount { get; set; }
    public PageInfoNode? PageInfo { get; set; }
    public List<RepoNode?>? Nodes { get; set; }
}

sealed class PageInfoNode
{
    public bool HasNextPage { get; set; }
    public string? EndCursor { get; set; }
}

sealed class RepoNode
{
    public long DatabaseId { get; set; }
    public string Name { get; set; } = "";
    public string NameWithOwner { get; set; } = "";
    public string? Description { get; set; }
    public int StargazerCount { get; set; }
    public int ForkCount { get; set; }
    public int DiskUsage { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string Url { get; set; } = "";
    public string? HomepageUrl { get; set; }
    public bool IsPrivate { get; set; }
    public bool IsFork { get; set; }
    public bool IsArchived { get; set; }
    public LanguageNameNode? PrimaryLanguage { get; set; }
    public CountNode? Issues { get; set; }
    public TopicsConnection? RepositoryTopics { get; set; }
    public LanguagesConnection? Languages { get; set; }
}

sealed class LanguageNameNode
{
    public string Name { get; set; } = "";
}

sealed class TopicsConnection
{
    public List<TopicNode>? Nodes { get; set; }
}

sealed class TopicNode
{
    public TopicNameNode? Topic { get; set; }
}

sealed class TopicNameNode
{
    public string Name { get; set; } = "";
}

sealed class LanguagesConnection
{
    public List<LanguageEdge>? Edges { get; set; }
}

sealed class LanguageEdge
{
    public long Size { get; set; }
    public LanguageNameNode? Node { get; set; }
}
