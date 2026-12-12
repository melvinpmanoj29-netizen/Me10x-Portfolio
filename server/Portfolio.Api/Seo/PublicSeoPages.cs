using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Portfolio.Api.Data;

namespace Portfolio.Api.Seo;

/// <summary>Renders a small, encoded public fallback into the built SPA template for direct requests and crawlers.</summary>
public static class PublicSeoPages
{
    public static async Task<IResult> NotFoundAsync(HttpContext context, IConfiguration config, CancellationToken ct)
    {
        var templatePath = config["Frontend:IndexPath"]; if (string.IsNullOrWhiteSpace(templatePath) || !File.Exists(templatePath)) return Results.NotFound();
        var template = await File.ReadAllTextAsync(templatePath, ct); const string start = "<!--seo-head-start-->"; const string end = "<!--seo-head-end-->"; var first = template.IndexOf(start, StringComparison.Ordinal); var last = template.IndexOf(end, StringComparison.Ordinal);
        if (first < 0 || last < first || !template.Contains("<!--seo-content-->", StringComparison.Ordinal)) return Results.NotFound();
        var html = template[..first] + "<title>Page not found | ME10X</title><meta name=\"robots\" content=\"noindex, nofollow\">" + template[(last + end.Length)..];
        html = html.Replace("<!--seo-content-->", "<main><h1>Page not found</h1><a href=\"/\">Back to portfolio</a></main>", StringComparison.Ordinal);
        context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow"; return Results.Content(html, "text/html; charset=utf-8", statusCode: 404);
    }
    public static async Task<IResult> RenderAsync(string page, PortfolioDatabase database, IConfiguration config, CancellationToken ct)
    {
        var templatePath = config["Frontend:IndexPath"];
        if (!database.IsConfigured || string.IsNullOrWhiteSpace(templatePath) || !File.Exists(templatePath) || !Uri.TryCreate(config["Site:PublicUrl"], UriKind.Absolute, out var site) || site.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(site.UserInfo) || site.AbsolutePath != "/" || !string.IsNullOrEmpty(site.Query) || !string.IsNullOrEmpty(site.Fragment)) return Results.StatusCode(503);
        var origin = site.GetLeftPart(UriPartial.Authority); var encoder = HtmlEncoder.Default;
        await using var db = await database.OpenConnectionAsync(ct);
        string title, description, path, heading; string? structured = null; var body = new StringBuilder();
        if (page == "home")
        {
            await using var command = PortfolioDatabase.CreateCommand(db, "SELECT full_name,brand_name,headline,bio FROM dbo.public_profile WHERE id=1 AND status='published'"); await using var reader = await command.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) return Results.NotFound();
            var name = reader.GetString(0); var brand = reader.GetString(1); var headline = reader.IsDBNull(2) ? "" : reader.GetString(2); var bio = reader.IsDBNull(3) ? "" : reader.GetString(3);
            title = name + " | " + brand; description = string.IsNullOrWhiteSpace(bio) ? headline : bio; heading = name; path = "/";
            body.Append("<p>").Append(encoder.Encode(headline)).Append("</p><p>").Append(encoder.Encode(bio)).Append("</p>");
            structured = JsonSerializer.Serialize(new Dictionary<string, string> { ["@context"] = "https://schema.org", ["@type"] = "Person", ["name"] = name, ["jobTitle"] = headline, ["url"] = origin + "/" });
        }
        else if (page == "projects")
        {
            title = "Projects | ME10X"; description = "Explore projects by Melvin P Manoj."; heading = "Projects"; path = "/projects";
            await using var command = PortfolioDatabase.CreateCommand(db, "SELECT title,slug,short_description FROM dbo.projects WHERE status='published' AND deleted_at IS NULL ORDER BY display_order,id"); await using var reader = await command.ExecuteReaderAsync(ct); body.Append("<ul>");
            while (await reader.ReadAsync(ct)) { var url = "/projects/" + Uri.EscapeDataString(reader.GetString(1)); body.Append("<li><a href=\"").Append(encoder.Encode(url)).Append("\">").Append(encoder.Encode(reader.GetString(0))).Append("</a>"); if (!reader.IsDBNull(2)) body.Append("<p>").Append(encoder.Encode(reader.GetString(2))).Append("</p>"); body.Append("</li>"); } body.Append("</ul>");
        }
        else if (page == "achievements")
        {
            title = "Achievements | ME10X"; description = "Achievements and certifications by Melvin P Manoj."; heading = "Achievements & certifications"; path = "/achievements";
            await using var command = PortfolioDatabase.CreateCommand(db, "SELECT title,description FROM dbo.achievements WHERE status='published' ORDER BY display_order,id"); await using var reader = await command.ExecuteReaderAsync(ct); body.Append("<ul>");
            while (await reader.ReadAsync(ct)) { body.Append("<li>").Append(encoder.Encode(reader.GetString(0))); if (!reader.IsDBNull(1)) body.Append(" — ").Append(encoder.Encode(reader.GetString(1))); body.Append("</li>"); } body.Append("</ul>");
        }
        else if (page == "resume")
        {
            title = "Résumé | ME10X"; description = "Résumé of Melvin P Manoj."; heading = "Résumé"; path = "/resume";
            await using var command = PortfolioDatabase.CreateCommand(db, "SELECT COUNT(*) FROM dbo.public_profile p JOIN dbo.media_assets m ON m.id=p.resume_media_id WHERE p.id=1 AND p.status='published' AND m.status='published' AND m.mime_type='application/pdf'");
            if (Convert.ToInt32(await command.ExecuteScalarAsync(ct)) == 1) body.Append("<a href=\"/api/resume/download\">Download résumé</a>"); else body.Append("<p>No résumé is currently available.</p>");
        }
        else return Results.NotFound();
        var canonical = origin + path; var head = new StringBuilder().Append("<title>").Append(encoder.Encode(title)).Append("</title><meta name=\"description\" content=\"").Append(encoder.Encode(description)).Append("\"><link rel=\"canonical\" href=\"").Append(encoder.Encode(canonical)).Append("\"><meta property=\"og:title\" content=\"").Append(encoder.Encode(title)).Append("\"><meta property=\"og:description\" content=\"").Append(encoder.Encode(description)).Append("\"><meta property=\"og:type\" content=\"website\"><meta property=\"og:url\" content=\"").Append(encoder.Encode(canonical)).Append("\"><meta name=\"twitter:card\" content=\"summary\"><meta name=\"twitter:title\" content=\"").Append(encoder.Encode(title)).Append("\"><meta name=\"twitter:description\" content=\"").Append(encoder.Encode(description)).Append("\">");
        if (structured is not null) head.Append("<script id=\"page-structured-data\" type=\"application/ld+json\">").Append(structured).Append("</script>");
        var template = await File.ReadAllTextAsync(templatePath, ct); const string start = "<!--seo-head-start-->"; const string end = "<!--seo-head-end-->"; var first = template.IndexOf(start, StringComparison.Ordinal); var last = template.IndexOf(end, StringComparison.Ordinal);
        if (first < 0 || last < first || !template.Contains("<!--seo-content-->", StringComparison.Ordinal)) return Results.StatusCode(503);
        var html = template[..first] + head + template[(last + end.Length)..]; html = html.Replace("<!--seo-content-->", "<main><h1>" + encoder.Encode(heading) + "</h1>" + body + "</main>", StringComparison.Ordinal);
        return Results.Content(html, "text/html; charset=utf-8");
    }
}
