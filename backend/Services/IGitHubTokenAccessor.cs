namespace GitHubInsightsPro.Services;

public interface IGitHubTokenAccessor
{
    /// <summary>Only the end-user token (Bearer / cookie), never the server PAT.</summary>
    string? GetUserToken();

    /// <summary>User token if present, otherwise server PAT fallback.</summary>
    string? GetToken();
}

public sealed class HttpGitHubTokenAccessor(IHttpContextAccessor http, IConfiguration config) : IGitHubTokenAccessor
{
    public const string CookieName = "gh_token";

    public string? GetUserToken()
    {
        var ctx = http.HttpContext;
        if (ctx is null) return null;

        if (ctx.Request.Cookies.TryGetValue(CookieName, out var cookie) && !string.IsNullOrWhiteSpace(cookie))
            return cookie;

        var auth = ctx.Request.Headers.Authorization.FirstOrDefault();
        if (!string.IsNullOrEmpty(auth) && auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return auth["Bearer ".Length..].Trim();

        return null;
    }

    public string? GetToken() => GetUserToken() ?? config["GitHub:Token"];
}
