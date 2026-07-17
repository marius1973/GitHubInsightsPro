using System.Globalization;
using System.Net;
using System.Text;

namespace GitHubInsightsPro.Services;

/// <summary>
/// Generates shareable SVG cards (README widgets + Open Graph previews).
/// SVG is the github-readme-stats pattern; crawlers that need raster can still
/// preview via the HTML share page.
/// </summary>
public sealed class CardRenderService
{
    public string RenderStatsWidget(UserInsights insights, string theme = "light")
    {
        var dark = theme.Equals("dark", StringComparison.OrdinalIgnoreCase);
        var bg = dark ? "#0d1117" : "#ffffff";
        var border = dark ? "#30363d" : "#e5e7eb";
        var title = dark ? "#58a6ff" : "#2563eb";
        var text = dark ? "#c9d1d9" : "#1f2937";
        var muted = dark ? "#8b949e" : "#6b7280";

        var p = insights.Profile;
        var s = insights.Stats;
        var name = WebUtility.HtmlEncode(p.Name ?? p.Username);
        var login = WebUtility.HtmlEncode(p.Username);

        return $$"""
            <svg xmlns="http://www.w3.org/2000/svg" width="480" height="195" viewBox="0 0 480 195" role="img" aria-label="GitHub stats for {{login}}">
              <title>GitHub Insights — @{{login}}</title>
              <rect width="480" height="195" rx="12" fill="{{bg}}" stroke="{{border}}" stroke-width="1"/>
              <text x="24" y="36" fill="{{title}}" font-family="Segoe UI, Ubuntu, Sans-Serif" font-size="18" font-weight="700">@{{login}}</text>
              <text x="24" y="58" fill="{{muted}}" font-family="Segoe UI, Ubuntu, Sans-Serif" font-size="12">{{name}} · GitHub Insights Pro</text>
              <g font-family="Segoe UI, Ubuntu, Sans-Serif" font-size="13">
                <text x="24" y="100" fill="{{muted}}">Stars</text>
                <text x="140" y="100" fill="{{text}}" font-weight="700">{{p.TotalStars:N0}}</text>
                <text x="250" y="100" fill="{{muted}}">Followers</text>
                <text x="370" y="100" fill="{{text}}" font-weight="700">{{p.Followers:N0}}</text>
                <text x="24" y="128" fill="{{muted}}">Commits (yr)</text>
                <text x="140" y="128" fill="{{text}}" font-weight="700">{{s.TotalCommits:N0}}</text>
                <text x="250" y="128" fill="{{muted}}">PRs (yr)</text>
                <text x="370" y="128" fill="{{text}}" font-weight="700">{{s.TotalPRs:N0}}</text>
                <text x="24" y="156" fill="{{muted}}">Repos</text>
                <text x="140" y="156" fill="{{text}}" font-weight="700">{{p.PublicRepos:N0}}</text>
                <text x="250" y="156" fill="{{muted}}">Streak</text>
                <text x="370" y="156" fill="{{text}}" font-weight="700">{{s.CurrentStreak}}d</text>
              </g>
              <text x="24" y="182" fill="{{muted}}" font-family="Segoe UI, Ubuntu, Sans-Serif" font-size="10">contributions: {{insights.Contributions.TotalContributions:N0}} (last year)</text>
            </svg>
            """;
    }

    public string RenderLanguagesWidget(UserInsights insights, string theme = "light")
    {
        var dark = theme.Equals("dark", StringComparison.OrdinalIgnoreCase);
        var bg = dark ? "#0d1117" : "#ffffff";
        var border = dark ? "#30363d" : "#e5e7eb";
        var title = dark ? "#58a6ff" : "#2563eb";
        var text = dark ? "#c9d1d9" : "#1f2937";
        var muted = dark ? "#8b949e" : "#6b7280";
        var track = dark ? "#21262d" : "#f3f4f6";

        var login = WebUtility.HtmlEncode(insights.Profile.Username);
        var langs = insights.Languages.Take(5).ToList();
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $$"""
            <svg xmlns="http://www.w3.org/2000/svg" width="380" height="{{160 + langs.Count * 28}}" viewBox="0 0 380 {{160 + langs.Count * 28}}" role="img" aria-label="Top languages for {{login}}">
              <title>Top languages — @{{login}}</title>
              <rect width="380" height="{{160 + langs.Count * 28}}" rx="12" fill="{{bg}}" stroke="{{border}}" stroke-width="1"/>
              <text x="24" y="36" fill="{{title}}" font-family="Segoe UI, Ubuntu, Sans-Serif" font-size="16" font-weight="700">Top Languages</text>
              <text x="24" y="56" fill="{{muted}}" font-family="Segoe UI, Ubuntu, Sans-Serif" font-size="12">@{{login}}</text>
            """);

        var y = 80;
        var colors = new[] { "#3178c6", "#f1e05a", "#3572A5", "#178600", "#dea584" };
        for (var i = 0; i < langs.Count; i++)
        {
            var lang = langs[i];
            var pct = Math.Clamp(lang.Percentage, 0, 100);
            var barW = (int)(300 * pct / 100);
            var label = WebUtility.HtmlEncode(lang.Language);
            var color = colors[i % colors.Length];
            sb.Append(CultureInfo.InvariantCulture, $$"""
              <text x="24" y="{{y}}" fill="{{text}}" font-family="Segoe UI, Ubuntu, Sans-Serif" font-size="12">{{label}}</text>
              <text x="340" y="{{y}}" fill="{{muted}}" font-family="Segoe UI, Ubuntu, Sans-Serif" font-size="12" text-anchor="end">{{pct.ToString("0.0", CultureInfo.InvariantCulture)}}%</text>
              <rect x="24" y="{{y + 6}}" width="300" height="8" rx="4" fill="{{track}}"/>
              <rect x="24" y="{{y + 6}}" width="{{barW}}" height="8" rx="4" fill="{{color}}"/>
            """);
            y += 28;
        }

        if (langs.Count == 0)
        {
            sb.Append(CultureInfo.InvariantCulture, $$"""
              <text x="24" y="100" fill="{{muted}}" font-family="Segoe UI, Ubuntu, Sans-Serif" font-size="13">No language data (no non-fork repos).</text>
            """);
        }

        sb.Append("</svg>");
        return sb.ToString();
    }

    public string RenderOgCard(UserInsights insights)
    {
        var p = insights.Profile;
        var s = insights.Stats;
        var name = WebUtility.HtmlEncode(p.Name ?? p.Username);
        var login = WebUtility.HtmlEncode(p.Username);
        var bio = WebUtility.HtmlEncode(Truncate(p.Bio ?? "GitHub profile insights", 80));

        // 1200x630 — Open Graph recommended size
        return $$"""
            <svg xmlns="http://www.w3.org/2000/svg" width="1200" height="630" viewBox="0 0 1200 630" role="img" aria-label="{{name}} on GitHub Insights Pro">
              <defs>
                <linearGradient id="bg" x1="0" y1="0" x2="1" y2="1">
                  <stop offset="0%" stop-color="#0f172a"/>
                  <stop offset="100%" stop-color="#1e3a5f"/>
                </linearGradient>
              </defs>
              <rect width="1200" height="630" fill="url(#bg)"/>
              <circle cx="1080" cy="80" r="180" fill="#3b82f6" opacity="0.15"/>
              <circle cx="100" cy="560" r="160" fill="#8b5cf6" opacity="0.12"/>
              <text x="80" y="120" fill="#93c5fd" font-family="Segoe UI, Ubuntu, Sans-Serif" font-size="28" font-weight="600">GitHub Insights Pro</text>
              <text x="80" y="220" fill="#ffffff" font-family="Segoe UI, Ubuntu, Sans-Serif" font-size="64" font-weight="700">@{{login}}</text>
              <text x="80" y="280" fill="#cbd5e1" font-family="Segoe UI, Ubuntu, Sans-Serif" font-size="28">{{name}}</text>
              <text x="80" y="330" fill="#94a3b8" font-family="Segoe UI, Ubuntu, Sans-Serif" font-size="22">{{bio}}</text>
              <g font-family="Segoe UI, Ubuntu, Sans-Serif" fill="#e2e8f0">
                <text x="80" y="440" font-size="20" fill="#94a3b8">Stars</text>
                <text x="80" y="490" font-size="40" font-weight="700">{{p.TotalStars:N0}}</text>
                <text x="280" y="440" font-size="20" fill="#94a3b8">Followers</text>
                <text x="280" y="490" font-size="40" font-weight="700">{{p.Followers:N0}}</text>
                <text x="520" y="440" font-size="20" fill="#94a3b8">Repos</text>
                <text x="520" y="490" font-size="40" font-weight="700">{{p.PublicRepos:N0}}</text>
                <text x="760" y="440" font-size="20" fill="#94a3b8">Commits (yr)</text>
                <text x="760" y="490" font-size="40" font-weight="700">{{s.TotalCommits:N0}}</text>
              </g>
              <text x="80" y="580" fill="#64748b" font-family="Segoe UI, Ubuntu, Sans-Serif" font-size="18">{{insights.Contributions.TotalContributions:N0}} contributions in the last year</text>
            </svg>
            """;
    }

    public string RenderShareHtml(string username, string frontendBase, string apiBase)
    {
        var profileUrl = $"{frontendBase.TrimEnd('/')}/user/{Uri.EscapeDataString(username)}";
        var imageUrl = $"{apiBase.TrimEnd('/')}/og/user/{Uri.EscapeDataString(username)}.svg";
        var title = $"@{username} · GitHub Insights Pro";
        var description = $"Stats, languages, contribution heatmap and trends for @{username}";

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
              <meta charset="utf-8"/>
              <title>{{WebUtility.HtmlEncode(title)}}</title>
              <meta name="description" content="{{WebUtility.HtmlEncode(description)}}"/>
              <meta property="og:type" content="website"/>
              <meta property="og:title" content="{{WebUtility.HtmlEncode(title)}}"/>
              <meta property="og:description" content="{{WebUtility.HtmlEncode(description)}}"/>
              <meta property="og:url" content="{{WebUtility.HtmlEncode(profileUrl)}}"/>
              <meta property="og:image" content="{{WebUtility.HtmlEncode(imageUrl)}}"/>
              <meta property="og:image:type" content="image/svg+xml"/>
              <meta property="og:image:width" content="1200"/>
              <meta property="og:image:height" content="630"/>
              <meta name="twitter:card" content="summary_large_image"/>
              <meta name="twitter:title" content="{{WebUtility.HtmlEncode(title)}}"/>
              <meta name="twitter:description" content="{{WebUtility.HtmlEncode(description)}}"/>
              <meta name="twitter:image" content="{{WebUtility.HtmlEncode(imageUrl)}}"/>
              <meta http-equiv="refresh" content="0;url={{WebUtility.HtmlEncode(profileUrl)}}"/>
              <link rel="canonical" href="{{WebUtility.HtmlEncode(profileUrl)}}"/>
            </head>
            <body>
              <p>Redirecting to <a href="{{WebUtility.HtmlEncode(profileUrl)}}">{{WebUtility.HtmlEncode(profileUrl)}}</a>…</p>
            </body>
            </html>
            """;
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..(max - 1)] + "…";
}
