using System.Security.Claims;

namespace Portfolio.Api.Security;

/// <summary>Server-side path canonicalization and role enforcement helpers for administrative routes.</summary>
public static class AdminAccessControl
{
    public const string AdminRole = "Admin";
    public const string AdminPolicyName = "AdminOnly";

    public static bool IsAdminPrincipal(ClaimsPrincipal? principal) =>
        principal?.Identity?.IsAuthenticated == true && principal.IsInRole(AdminRole);

    public static string NormalizePath(string? rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath)) return "/";
        var decoded = rawPath;
        for (var pass = 0; pass < 2; pass++)
        {
            var next = Uri.UnescapeDataString(decoded);
            if (string.Equals(next, decoded, StringComparison.Ordinal)) break;
            decoded = next;
        }

        var segments = new List<string>();
        foreach (var rawSegment in decoded.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (rawSegment == ".") continue;
            if (rawSegment == "..")
            {
                if (segments.Count > 0) segments.RemoveAt(segments.Count - 1);
                continue;
            }
            segments.Add(rawSegment);
        }

        return segments.Count == 0 ? "/" : "/" + string.Join('/', segments).ToLowerInvariant();
    }

    public static bool IsAdminApiPath(string? normalizedPath) =>
        normalizedPath is not null &&
        (normalizedPath == "/api/admin" || normalizedPath.StartsWith("/api/admin/", StringComparison.Ordinal));

    public static bool IsAdminShellPath(string? normalizedPath) =>
        normalizedPath is not null &&
        (normalizedPath == "/admin" || normalizedPath.StartsWith("/admin/", StringComparison.Ordinal));
}

