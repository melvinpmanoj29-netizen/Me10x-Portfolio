using System.Collections.Concurrent;
using System.Text;
using System.Text.RegularExpressions;

namespace Portfolio.Api.Security;

public static partial class SocialIcons
{
    public sealed record CachedIcon(byte[] Bytes, string ContentType, DateTimeOffset ExpiresAt);

    private static readonly ConcurrentDictionary<string, CachedIcon> Cache = new(StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, string> Aliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ["twitter"] = "x",
        ["x"] = "x",
        ["linkedin"] = "linkedin",
        ["github"] = "github",
        ["gitlab"] = "gitlab",
        ["bitbucket"] = "bitbucket",
        ["stackoverflow"] = "stackoverflow",
        ["stack-overflow"] = "stackoverflow",
        ["devto"] = "devdotto",
        ["dev.to"] = "devdotto",
        ["instagram"] = "instagram",
        ["youtube"] = "youtube",
        ["leetcode"] = "leetcode",
        ["hackerrank"] = "hackerrank",
        ["codechef"] = "codechef",
        ["codeforces"] = "codeforces",
        ["kaggle"] = "kaggle",
        ["medium"] = "medium",
        ["dribbble"] = "dribbble",
        ["behance"] = "behance",
        ["discord"] = "discord",
        ["telegram"] = "telegram",
        ["whatsapp"] = "whatsapp",
        ["facebook"] = "facebook",
        ["reddit"] = "reddit",
        ["threads"] = "threads",
        ["bluesky"] = "bluesky",
        ["twitch"] = "twitch",
        ["hashnode"] = "hashnode",
        ["codepen"] = "codepen",
        ["npm"] = "npm",
        ["nuget"] = "nuget",
        ["docker"] = "docker",
    };

    [GeneratedRegex("[^a-z0-9]", RegexOptions.CultureInvariant)]
    private static partial Regex NonAlnum();

    [GeneratedRegex(@"<\s*(script|foreignObject|iframe|object|embed)\b|on[a-z]+\s*=|javascript:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UnsafeSvgPattern();

    public static string NormalizeSlug(string? platform)
    {
        if (string.IsNullOrWhiteSpace(platform)) return "";
        var trimmed = platform.Trim().ToLowerInvariant();
        if (Aliases.TryGetValue(trimmed, out var alias)) return alias;
        var compact = NonAlnum().Replace(trimmed, "");
        if (Aliases.TryGetValue(compact, out alias)) return alias;
        return compact.Length > 60 ? compact[..60] : compact;
    }

    public static async Task<CachedIcon?> FetchOrGetAsync(string? platform, string? url, IHttpClientFactory clients, CancellationToken ct)
    {
        var slug = NormalizeSlug(platform);
        var host = Uri.TryCreate(url, UriKind.Absolute, out var parsed) && parsed.Scheme == Uri.UriSchemeHttps && !string.IsNullOrWhiteSpace(parsed.Host)
            ? parsed.Host
            : (!string.IsNullOrEmpty(slug) ? $"{slug}.com" : "");
        if (string.IsNullOrEmpty(slug) && string.IsNullOrEmpty(host)) return null;

        var key = $"{slug}|{host}".ToLowerInvariant();
        if (Cache.TryGetValue(key, out var hit) && hit.ExpiresAt > DateTimeOffset.UtcNow) return hit;

        var client = clients.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(4);

        // 1. Search online symbol by platform name on Simple Icons CDN (gold accent #c9a66b)
        if (!string.IsNullOrEmpty(slug))
        {
            var svg = await TryFetchSvgAsync(client, $"https://cdn.simpleicons.org/{Uri.EscapeDataString(slug)}/c9a66b", ct);
            if (svg is not null)
            {
                var entry = new CachedIcon(svg, "image/svg+xml; charset=utf-8", DateTimeOffset.UtcNow.AddHours(24));
                Store(key, entry);
                return entry;
            }
        }

        // 2. Fallback: download site symbol favicon by domain
        if (!string.IsNullOrEmpty(host))
        {
            var favicon = await TryFetchFaviconAsync(client, $"https://www.google.com/s2/favicons?domain={Uri.EscapeDataString(host)}&sz=64", ct);
            if (favicon is not null)
            {
                var entry = new CachedIcon(favicon.Value.Bytes, favicon.Value.ContentType, DateTimeOffset.UtcNow.AddHours(24));
                Store(key, entry);
                return entry;
            }
        }

        return null;
    }

    private static void Store(string key, CachedIcon entry)
    {
        if (Cache.Count > 250) Cache.Clear();
        Cache[key] = entry;
    }

    private static async Task<byte[]?> TryFetchSvgAsync(HttpClient client, string endpoint, CancellationToken ct)
    {
        try
        {
            using var res = await client.GetAsync(endpoint, ct);
            if (!res.IsSuccessStatusCode) return null;
            var contentType = res.Content.Headers.ContentType?.MediaType;
            if (!string.Equals(contentType, "image/svg+xml", StringComparison.OrdinalIgnoreCase)) return null;
            var bytes = await res.Content.ReadAsByteArrayAsync(ct);
            if (bytes.Length is 0 or > 100_000) return null;
            var text = Encoding.UTF8.GetString(bytes);
            if (!text.Contains("<svg", StringComparison.OrdinalIgnoreCase) || UnsafeSvgPattern().IsMatch(text)) return null;
            return bytes;
        }
        catch { return null; }
    }

    private static async Task<(byte[] Bytes, string ContentType)?> TryFetchFaviconAsync(HttpClient client, string endpoint, CancellationToken ct)
    {
        try
        {
            using var res = await client.GetAsync(endpoint, ct);
            if (!res.IsSuccessStatusCode) return null;
            var contentType = res.Content.Headers.ContentType?.MediaType ?? "";
            if (!contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) || contentType.Contains("svg", StringComparison.OrdinalIgnoreCase)) return null;
            var bytes = await res.Content.ReadAsByteArrayAsync(ct);
            if (bytes.Length is 0 or > 100_000) return null;
            return (bytes, contentType);
        }
        catch { return null; }
    }
}
