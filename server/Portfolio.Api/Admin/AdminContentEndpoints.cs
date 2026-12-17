using Microsoft.AspNetCore.Antiforgery;
using Portfolio.Api.Data;
using System.Data;
using System.Data.Common;
using System.Text.RegularExpressions;

namespace Portfolio.Api.Admin;

public static partial class AdminContentEndpoints
{
    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SlugPattern();

    private static bool IsValidStatus(string? status) => status is "draft" or "published" or "archived";

    private static bool IsValidOptionalUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return true;
        return url.Length <= 2048 && Uri.TryCreate(url.Trim(), UriKind.Absolute, out var parsed) && (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps);
    }

    private static async Task<bool> ValidateCsrfAsync(HttpContext context, IAntiforgery antiforgery)
    {
        try { await antiforgery.ValidateRequestAsync(context); return true; }
        catch (AntiforgeryValidationException) { return false; }
    }

    private static string? NullIfWhiteSpace(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static void MapAdminContentEndpoints(this WebApplication app)
    {
        void RequireAdmin(RouteHandlerBuilder builder) => builder.RequireAuthorization(policy => policy.RequireRole("Admin"));

        RequireAdmin(app.MapGet("/api/admin/profile", async (PortfolioDatabase database, CancellationToken ct) =>
        {
            if (!database.IsConfigured) return Results.StatusCode(503);
            await using var db = await database.OpenConnectionAsync(ct);
            await using var command = PortfolioDatabase.CreateCommand(db, "SELECT full_name,brand_name,headline,tagline,bio,availability,status FROM dbo.public_profile WHERE id=1");
            await using var reader = await command.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) return Results.NotFound();
            return Results.Ok(new
            {
                fullName = reader.GetString(0),
                brandName = reader.GetString(1),
                headline = reader.IsDBNull(2) ? null : reader.GetString(2),
                tagline = reader.IsDBNull(3) ? null : reader.GetString(3),
                bio = reader.IsDBNull(4) ? null : reader.GetString(4),
                availability = reader.IsDBNull(5) ? null : reader.GetString(5),
                status = reader.GetString(6)
            });
        }));

        RequireAdmin(app.MapPut("/api/admin/profile", async (ProfileRequest item, HttpContext context, PortfolioDatabase database, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (string.IsNullOrWhiteSpace(item.FullName) || item.FullName.Trim().Length > 200 ||
                string.IsNullOrWhiteSpace(item.BrandName) || item.BrandName.Trim().Length > 100 ||
                item.Headline?.Trim().Length > 300 || item.Tagline?.Trim().Length > 300 ||
                item.Bio?.Trim().Length > 10000 || item.Availability?.Trim().Length > 200 ||
                !IsValidStatus(item.Status))
                return Results.BadRequest();
            if (!database.IsConfigured) return Results.StatusCode(503);
            await using var db = await database.OpenConnectionAsync(ct);
            await using var command = PortfolioDatabase.CreateCommand(db, "UPDATE dbo.public_profile SET full_name=@full,brand_name=@brand,headline=@headline,tagline=@tagline,bio=@bio,availability=@availability,status=@status WHERE id=1");
            PortfolioDatabase.AddParam(command, "@full", DbType.String, item.FullName.Trim(), 200);
            PortfolioDatabase.AddParam(command, "@brand", DbType.String, item.BrandName.Trim(), 100);
            PortfolioDatabase.AddParam(command, "@headline", DbType.String, NullIfWhiteSpace(item.Headline), 300);
            PortfolioDatabase.AddParam(command, "@tagline", DbType.String, NullIfWhiteSpace(item.Tagline), 300);
            PortfolioDatabase.AddParam(command, "@bio", DbType.String, NullIfWhiteSpace(item.Bio));
            PortfolioDatabase.AddParam(command, "@availability", DbType.String, NullIfWhiteSpace(item.Availability), 200);
            PortfolioDatabase.AddParam(command, "@status", DbType.String, item.Status, 16);
            return await command.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapGet("/api/admin/projects/{projectId:guid}", async (Guid projectId, PortfolioDatabase database, CancellationToken ct) =>
        {
            if (!database.IsConfigured) return Results.StatusCode(503);
            await using var db = await database.OpenConnectionAsync(ct);
            await using var command = PortfolioDatabase.CreateCommand(db, "SELECT id,title,slug,short_description,overview,problem_statement,solution,contributions,architecture,challenges,lessons_learned,project_type,project_state,repository_url,live_demo_url,status,featured,display_order,seo_title,seo_description FROM dbo.projects WHERE id=@id AND deleted_at IS NULL");
            PortfolioDatabase.AddParam(command, "@id", DbType.Guid, projectId);
            await using var reader = await command.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct)) return Results.NotFound();
            var dto = new
            {
                id = reader.GetGuid(0),
                title = reader.GetString(1),
                slug = reader.GetString(2),
                shortDescription = reader.IsDBNull(3) ? null : reader.GetString(3),
                overview = reader.IsDBNull(4) ? null : reader.GetString(4),
                problemStatement = reader.IsDBNull(5) ? null : reader.GetString(5),
                solution = reader.IsDBNull(6) ? null : reader.GetString(6),
                contributions = reader.IsDBNull(7) ? null : reader.GetString(7),
                architecture = reader.IsDBNull(8) ? null : reader.GetString(8),
                challenges = reader.IsDBNull(9) ? null : reader.GetString(9),
                lessonsLearned = reader.IsDBNull(10) ? null : reader.GetString(10),
                projectType = reader.IsDBNull(11) ? null : reader.GetString(11),
                projectState = reader.IsDBNull(12) ? null : reader.GetString(12),
                repositoryUrl = reader.IsDBNull(13) ? null : reader.GetString(13),
                liveDemoUrl = reader.IsDBNull(14) ? null : reader.GetString(14),
                status = reader.GetString(15),
                featured = reader.GetBoolean(16),
                displayOrder = reader.GetInt32(17),
                seoTitle = reader.IsDBNull(18) ? null : reader.GetString(18),
                seoDescription = reader.IsDBNull(19) ? null : reader.GetString(19)
            };
            await reader.DisposeAsync();
            var features = new List<string>();
            await using (var fCmd = PortfolioDatabase.CreateCommand(db, "SELECT content FROM dbo.project_features WHERE project_id=@id ORDER BY display_order,id"))
            {
                PortfolioDatabase.AddParam(fCmd, "@id", DbType.Guid, projectId);
                await using var fReader = await fCmd.ExecuteReaderAsync(ct);
                while (await fReader.ReadAsync(ct)) features.Add(fReader.GetString(0));
            }
            var technologies = new List<string>();
            await using (var tCmd = PortfolioDatabase.CreateCommand(db, "SELECT name FROM dbo.project_technologies WHERE project_id=@id ORDER BY name"))
            {
                PortfolioDatabase.AddParam(tCmd, "@id", DbType.Guid, projectId);
                await using var tReader = await tCmd.ExecuteReaderAsync(ct);
                while (await tReader.ReadAsync(ct)) technologies.Add(tReader.GetString(0));
            }
            return Results.Ok(new
            {
                dto.id, dto.title, dto.slug, dto.shortDescription, dto.overview, dto.problemStatement,
                dto.solution, dto.contributions, dto.architecture, dto.challenges, dto.lessonsLearned,
                dto.projectType, dto.projectState, dto.repositoryUrl, dto.liveDemoUrl, dto.status,
                dto.featured, dto.displayOrder, dto.seoTitle, dto.seoDescription, features, technologies
            });
        }));

        RequireAdmin(app.MapPost("/api/admin/projects", async (ProjectRequest item, HttpContext context, PortfolioDatabase database, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (!ValidateProject(item, out var slug)) return Results.BadRequest();
            if (!database.IsConfigured) return Results.StatusCode(503);
            var id = Guid.NewGuid();
            await using var db = await database.OpenConnectionAsync(ct);
            await using var tx = await db.BeginTransactionAsync(ct);
            await using (var dup = PortfolioDatabase.CreateCommand(db, "SELECT COUNT(*) FROM dbo.projects WHERE slug=@slug", tx))
            {
                PortfolioDatabase.AddParam(dup, "@slug", DbType.String, slug, 200);
                if (Convert.ToInt32(await dup.ExecuteScalarAsync(ct)) > 0) return Results.Conflict(new { error = "Slug already exists." });
            }
            await using (var cmd = PortfolioDatabase.CreateCommand(db, "INSERT INTO dbo.projects(id,title,slug,short_description,overview,problem_statement,solution,contributions,architecture,challenges,lessons_learned,project_type,project_state,repository_url,live_demo_url,status,featured,display_order) VALUES (@id,@title,@slug,@short,@overview,@problem,@solution,@contributions,@architecture,@challenges,@lessons,@type,@state,@repo,@demo,@status,@featured,@order)", tx))
            {
                PortfolioDatabase.AddParam(cmd, "@id", DbType.Guid, id);
                BindProjectParameters(cmd, item, slug);
                await cmd.ExecuteNonQueryAsync(ct);
            }
            await ReplaceProjectRelationsAsync(db, tx, id, item.Features, item.Technologies, ct);
            await tx.CommitAsync(ct);
            return Results.Ok(new { id });
        }));

        RequireAdmin(app.MapPut("/api/admin/projects/{projectId:guid}", async (Guid projectId, ProjectRequest item, HttpContext context, PortfolioDatabase database, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (!ValidateProject(item, out var slug)) return Results.BadRequest();
            if (!database.IsConfigured) return Results.StatusCode(503);
            await using var db = await database.OpenConnectionAsync(ct);
            await using var tx = await db.BeginTransactionAsync(ct);
            await using (var dup = PortfolioDatabase.CreateCommand(db, "SELECT COUNT(*) FROM dbo.projects WHERE slug=@slug AND id<>@id", tx))
            {
                PortfolioDatabase.AddParam(dup, "@slug", DbType.String, slug, 200);
                PortfolioDatabase.AddParam(dup, "@id", DbType.Guid, projectId);
                if (Convert.ToInt32(await dup.ExecuteScalarAsync(ct)) > 0) return Results.Conflict(new { error = "Slug already exists." });
            }
            await using (var cmd = PortfolioDatabase.CreateCommand(db, "UPDATE dbo.projects SET title=@title,slug=@slug,short_description=@short,overview=@overview,problem_statement=@problem,solution=@solution,contributions=@contributions,architecture=@architecture,challenges=@challenges,lessons_learned=@lessons,project_type=@type,project_state=@state,repository_url=@repo,live_demo_url=@demo,status=@status,featured=@featured,display_order=@order WHERE id=@id AND deleted_at IS NULL", tx))
            {
                PortfolioDatabase.AddParam(cmd, "@id", DbType.Guid, projectId);
                BindProjectParameters(cmd, item, slug);
                if (await cmd.ExecuteNonQueryAsync(ct) != 1) return Results.NotFound();
            }
            await ReplaceProjectRelationsAsync(db, tx, projectId, item.Features, item.Technologies, ct);
            await tx.CommitAsync(ct);
            return Results.NoContent();
        }));

        RequireAdmin(app.MapDelete("/api/admin/projects/{projectId:guid}", async (Guid projectId, HttpContext context, PortfolioDatabase database, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (!database.IsConfigured) return Results.StatusCode(503);
            await using var db = await database.OpenConnectionAsync(ct);
            await using var cmd = PortfolioDatabase.CreateCommand(db, "UPDATE dbo.projects SET deleted_at=SYSUTCDATETIME() WHERE id=@id AND deleted_at IS NULL");
            PortfolioDatabase.AddParam(cmd, "@id", DbType.Guid, projectId);
            return await cmd.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapDelete("/api/admin/skills/{id:guid}", async (Guid id, HttpContext context, PortfolioDatabase database, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (!database.IsConfigured) return Results.StatusCode(503);
            await using var db = await database.OpenConnectionAsync(ct);
            await using var cmd = PortfolioDatabase.CreateCommand(db, "DELETE FROM dbo.skills WHERE id=@id");
            PortfolioDatabase.AddParam(cmd, "@id", DbType.Guid, id);
            return await cmd.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapGet("/api/admin/achievements", async (PortfolioDatabase database, CancellationToken ct) =>
        {
            if (!database.IsConfigured) return Results.StatusCode(503);
            await using var db = await database.OpenConnectionAsync(ct);
            await using var cmd = PortfolioDatabase.CreateCommand(db, "SELECT id,title,description,status,display_order,media_id FROM dbo.achievements ORDER BY display_order,id");
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            var items = new List<object>();
            while (await reader.ReadAsync(ct)) items.Add(new { id = reader.GetGuid(0), title = reader.GetString(1), description = reader.IsDBNull(2) ? null : reader.GetString(2), status = reader.GetString(3), displayOrder = reader.GetInt32(4), mediaId = reader.IsDBNull(5) ? (Guid?)null : reader.GetGuid(5) });
            return Results.Ok(items);
        }));

        RequireAdmin(app.MapPost("/api/admin/achievements", async (AchievementRequest item, HttpContext context, PortfolioDatabase database, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (string.IsNullOrWhiteSpace(item.Title) || item.Title.Trim().Length > 300 || item.Description?.Length > 5000 || !IsValidStatus(item.Status)) return Results.BadRequest();
            if (!database.IsConfigured) return Results.StatusCode(503);
            var id = Guid.NewGuid();
            await using var db = await database.OpenConnectionAsync(ct);
            if (item.MediaId.HasValue)
            {
                await using var checkMedia = PortfolioDatabase.CreateCommand(db, "SELECT COUNT(*) FROM dbo.media_assets WHERE id=@media AND mime_type IN ('image/jpeg','image/png','image/webp')");
                PortfolioDatabase.AddParam(checkMedia, "@media", DbType.Guid, item.MediaId.Value);
                if (Convert.ToInt32(await checkMedia.ExecuteScalarAsync(ct)) != 1) return Results.BadRequest();
            }
            await using var cmd = PortfolioDatabase.CreateCommand(db, "INSERT INTO dbo.achievements(id,title,description,status,display_order,media_id) VALUES (@id,@title,@desc,@status,@order,@media)");
            PortfolioDatabase.AddParam(cmd, "@id", DbType.Guid, id);
            PortfolioDatabase.AddParam(cmd, "@title", DbType.String, item.Title.Trim(), 300);
            PortfolioDatabase.AddParam(cmd, "@desc", DbType.String, NullIfWhiteSpace(item.Description));
            PortfolioDatabase.AddParam(cmd, "@status", DbType.String, item.Status, 16);
            PortfolioDatabase.AddParam(cmd, "@order", DbType.Int32, item.DisplayOrder);
            PortfolioDatabase.AddParam(cmd, "@media", DbType.Guid, item.MediaId);
            await cmd.ExecuteNonQueryAsync(ct);
            return Results.Ok(new { id });
        }));

        RequireAdmin(app.MapPut("/api/admin/achievements/{id:guid}", async (Guid id, AchievementRequest item, HttpContext context, PortfolioDatabase database, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (string.IsNullOrWhiteSpace(item.Title) || item.Title.Trim().Length > 300 || item.Description?.Length > 5000 || !IsValidStatus(item.Status)) return Results.BadRequest();
            if (!database.IsConfigured) return Results.StatusCode(503);
            await using var db = await database.OpenConnectionAsync(ct);
            if (item.MediaId.HasValue)
            {
                await using var checkMedia = PortfolioDatabase.CreateCommand(db, "SELECT COUNT(*) FROM dbo.media_assets WHERE id=@media AND mime_type IN ('image/jpeg','image/png','image/webp')");
                PortfolioDatabase.AddParam(checkMedia, "@media", DbType.Guid, item.MediaId.Value);
                if (Convert.ToInt32(await checkMedia.ExecuteScalarAsync(ct)) != 1) return Results.BadRequest();
            }
            await using var cmd = PortfolioDatabase.CreateCommand(db, "UPDATE dbo.achievements SET title=@title,description=@desc,status=@status,display_order=@order,media_id=@media WHERE id=@id");
            PortfolioDatabase.AddParam(cmd, "@id", DbType.Guid, id);
            PortfolioDatabase.AddParam(cmd, "@title", DbType.String, item.Title.Trim(), 300);
            PortfolioDatabase.AddParam(cmd, "@desc", DbType.String, NullIfWhiteSpace(item.Description));
            PortfolioDatabase.AddParam(cmd, "@status", DbType.String, item.Status, 16);
            PortfolioDatabase.AddParam(cmd, "@order", DbType.Int32, item.DisplayOrder);
            PortfolioDatabase.AddParam(cmd, "@media", DbType.Guid, item.MediaId);
            return await cmd.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapDelete("/api/admin/achievements/{id:guid}", async (Guid id, HttpContext context, PortfolioDatabase database, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (!database.IsConfigured) return Results.StatusCode(503);
            await using var db = await database.OpenConnectionAsync(ct);
            await using var cmd = PortfolioDatabase.CreateCommand(db, "DELETE FROM dbo.achievements WHERE id=@id");
            PortfolioDatabase.AddParam(cmd, "@id", DbType.Guid, id);
            return await cmd.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapGet("/api/admin/experiences", async (PortfolioDatabase database, CancellationToken ct) =>
        {
            if (!database.IsConfigured) return Results.StatusCode(503);
            await using var db = await database.OpenConnectionAsync(ct);
            await using var cmd = PortfolioDatabase.CreateCommand(db, "SELECT id,title,organisation,description,status,display_order FROM dbo.experiences ORDER BY display_order,id");
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            var items = new List<object>();
            while (await reader.ReadAsync(ct)) items.Add(new { id = reader.GetGuid(0), title = reader.GetString(1), organisation = reader.GetString(2), description = reader.IsDBNull(3) ? null : reader.GetString(3), status = reader.GetString(4), displayOrder = reader.GetInt32(5) });
            return Results.Ok(items);
        }));

        RequireAdmin(app.MapPost("/api/admin/experiences", async (ExperienceRequest item, HttpContext context, PortfolioDatabase database, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (string.IsNullOrWhiteSpace(item.Title) || item.Title.Trim().Length > 300 || string.IsNullOrWhiteSpace(item.Organisation) || item.Organisation.Trim().Length > 300 || item.Description?.Length > 5000 || !IsValidStatus(item.Status)) return Results.BadRequest();
            if (!database.IsConfigured) return Results.StatusCode(503);
            var id = Guid.NewGuid();
            await using var db = await database.OpenConnectionAsync(ct);
            await using var cmd = PortfolioDatabase.CreateCommand(db, "INSERT INTO dbo.experiences(id,title,organisation,description,status,display_order) VALUES (@id,@title,@org,@desc,@status,@order)");
            PortfolioDatabase.AddParam(cmd, "@id", DbType.Guid, id);
            PortfolioDatabase.AddParam(cmd, "@title", DbType.String, item.Title.Trim(), 300);
            PortfolioDatabase.AddParam(cmd, "@org", DbType.String, item.Organisation.Trim(), 300);
            PortfolioDatabase.AddParam(cmd, "@desc", DbType.String, NullIfWhiteSpace(item.Description));
            PortfolioDatabase.AddParam(cmd, "@status", DbType.String, item.Status, 16);
            PortfolioDatabase.AddParam(cmd, "@order", DbType.Int32, item.DisplayOrder);
            await cmd.ExecuteNonQueryAsync(ct);
            return Results.Ok(new { id });
        }));

        RequireAdmin(app.MapPut("/api/admin/experiences/{id:guid}", async (Guid id, ExperienceRequest item, HttpContext context, PortfolioDatabase database, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (string.IsNullOrWhiteSpace(item.Title) || item.Title.Trim().Length > 300 || string.IsNullOrWhiteSpace(item.Organisation) || item.Organisation.Trim().Length > 300 || item.Description?.Length > 5000 || !IsValidStatus(item.Status)) return Results.BadRequest();
            if (!database.IsConfigured) return Results.StatusCode(503);
            await using var db = await database.OpenConnectionAsync(ct);
            await using var cmd = PortfolioDatabase.CreateCommand(db, "UPDATE dbo.experiences SET title=@title,organisation=@org,description=@desc,status=@status,display_order=@order WHERE id=@id");
            PortfolioDatabase.AddParam(cmd, "@id", DbType.Guid, id);
            PortfolioDatabase.AddParam(cmd, "@title", DbType.String, item.Title.Trim(), 300);
            PortfolioDatabase.AddParam(cmd, "@org", DbType.String, item.Organisation.Trim(), 300);
            PortfolioDatabase.AddParam(cmd, "@desc", DbType.String, NullIfWhiteSpace(item.Description));
            PortfolioDatabase.AddParam(cmd, "@status", DbType.String, item.Status, 16);
            PortfolioDatabase.AddParam(cmd, "@order", DbType.Int32, item.DisplayOrder);
            return await cmd.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapDelete("/api/admin/experiences/{id:guid}", async (Guid id, HttpContext context, PortfolioDatabase database, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (!database.IsConfigured) return Results.StatusCode(503);
            await using var db = await database.OpenConnectionAsync(ct);
            await using var cmd = PortfolioDatabase.CreateCommand(db, "DELETE FROM dbo.experiences WHERE id=@id");
            PortfolioDatabase.AddParam(cmd, "@id", DbType.Guid, id);
            return await cmd.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapGet("/api/admin/education", async (PortfolioDatabase database, CancellationToken ct) =>
        {
            if (!database.IsConfigured) return Results.StatusCode(503);
            await using var db = await database.OpenConnectionAsync(ct);
            await using var cmd = PortfolioDatabase.CreateCommand(db, "SELECT id,qualification,institution,description,status,display_order,cgpa,cgpa_scale,cgpa_semester,show_cgpa,show_cgpa_updated_date,cgpa_updated_at FROM dbo.education ORDER BY display_order,id");
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            var items = new List<object>();
            while (await reader.ReadAsync(ct)) items.Add(new { id = reader.GetGuid(0), qualification = reader.GetString(1), institution = reader.GetString(2),
                description = reader.IsDBNull(3) ? null : reader.GetString(3), status = reader.GetString(4), displayOrder = reader.GetInt32(5),
                cgpa = reader.IsDBNull(6) ? (decimal?)null : reader.GetDecimal(6), cgpaScale = reader.GetDecimal(7),
                cgpaSemester = reader.IsDBNull(8) ? (int?)null : reader.GetInt32(8), showCgpa = reader.GetBoolean(9),
                showCgpaUpdatedDate = reader.GetBoolean(10),
                cgpaUpdatedAt = reader.IsDBNull(11) ? (DateTime?)null : DateTime.SpecifyKind(reader.GetDateTime(11),DateTimeKind.Utc) });
            return Results.Ok(items);
        }));

        RequireAdmin(app.MapPost("/api/admin/education", async (EducationRequest item, HttpContext context, PortfolioDatabase database, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (!item.ValidPerformance() || string.IsNullOrWhiteSpace(item.Qualification) || item.Qualification.Trim().Length > 300 || string.IsNullOrWhiteSpace(item.Institution) || item.Institution.Trim().Length > 300 || item.Description?.Length > 5000 || !IsValidStatus(item.Status)) return Results.BadRequest();
            if (!database.IsConfigured) return Results.StatusCode(503);
            var id = Guid.NewGuid();
            await using var db = await database.OpenConnectionAsync(ct);
            await using var cmd = PortfolioDatabase.CreateCommand(db, """
                INSERT INTO dbo.education(id,qualification,institution,description,status,display_order,
                    cgpa,cgpa_scale,cgpa_semester,show_cgpa,show_cgpa_updated_date,cgpa_updated_at)
                VALUES (@id,@qual,@inst,@desc,@status,@order,@score,@scale,@semester,@show,@showDate,
                    CASE WHEN @score IS NOT NULL THEN SYSUTCDATETIME() END)
                """);
            item.BindPerformance(cmd);
            PortfolioDatabase.AddParam(cmd, "@id", DbType.Guid, id);
            PortfolioDatabase.AddParam(cmd, "@qual", DbType.String, item.Qualification.Trim(), 300);
            PortfolioDatabase.AddParam(cmd, "@inst", DbType.String, item.Institution.Trim(), 300);
            PortfolioDatabase.AddParam(cmd, "@desc", DbType.String, NullIfWhiteSpace(item.Description));
            PortfolioDatabase.AddParam(cmd, "@status", DbType.String, item.Status, 16);
            PortfolioDatabase.AddParam(cmd, "@order", DbType.Int32, item.DisplayOrder);
            await cmd.ExecuteNonQueryAsync(ct);
            return Results.Ok(new { id });
        }));

        RequireAdmin(app.MapPut("/api/admin/education/{id:guid}", async (Guid id, EducationRequest item, HttpContext context, PortfolioDatabase database, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (!item.ValidPerformance() || string.IsNullOrWhiteSpace(item.Qualification) || item.Qualification.Trim().Length > 300 || string.IsNullOrWhiteSpace(item.Institution) || item.Institution.Trim().Length > 300 || item.Description?.Length > 5000 || !IsValidStatus(item.Status)) return Results.BadRequest();
            if (!database.IsConfigured) return Results.StatusCode(503);
            await using var db = await database.OpenConnectionAsync(ct);
            await using var cmd = PortfolioDatabase.CreateCommand(db, """
                UPDATE dbo.education SET qualification=@qual,institution=@inst,description=@desc,status=@status,display_order=@order,
                    cgpa_updated_at=CASE WHEN @score IS NULL THEN NULL
                        WHEN cgpa IS NULL OR cgpa<>@score OR cgpa_scale<>@scale OR COALESCE(cgpa_semester,0)<>COALESCE(@semester,0)
                        THEN SYSUTCDATETIME() ELSE cgpa_updated_at END,
                    cgpa=@score,cgpa_scale=@scale,cgpa_semester=@semester,show_cgpa=@show,show_cgpa_updated_date=@showDate
                WHERE id=@id
                """);
            item.BindPerformance(cmd);
            PortfolioDatabase.AddParam(cmd, "@id", DbType.Guid, id);
            PortfolioDatabase.AddParam(cmd, "@qual", DbType.String, item.Qualification.Trim(), 300);
            PortfolioDatabase.AddParam(cmd, "@inst", DbType.String, item.Institution.Trim(), 300);
            PortfolioDatabase.AddParam(cmd, "@desc", DbType.String, NullIfWhiteSpace(item.Description));
            PortfolioDatabase.AddParam(cmd, "@status", DbType.String, item.Status, 16);
            PortfolioDatabase.AddParam(cmd, "@order", DbType.Int32, item.DisplayOrder);
            return await cmd.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapDelete("/api/admin/education/{id:guid}", async (Guid id, HttpContext context, PortfolioDatabase database, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (!database.IsConfigured) return Results.StatusCode(503);
            await using var db = await database.OpenConnectionAsync(ct);
            await using var cmd = PortfolioDatabase.CreateCommand(db, "DELETE FROM dbo.education WHERE id=@id");
            PortfolioDatabase.AddParam(cmd, "@id", DbType.Guid, id);
            return await cmd.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapDelete("/api/admin/media/{id:guid}", async (Guid id, HttpContext context, PortfolioDatabase database, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (!database.IsConfigured) return Results.StatusCode(503);
            await using var db = await database.OpenConnectionAsync(ct);
            await using var tx = await db.BeginTransactionAsync(ct);
            await using (var references = PortfolioDatabase.CreateCommand(db, "SELECT (SELECT COUNT(*) FROM dbo.public_profile WHERE portrait_media_id=@id OR resume_media_id=@id)+(SELECT COUNT(*) FROM dbo.project_media WHERE media_id=@id)+(SELECT COUNT(*) FROM dbo.achievements WHERE media_id=@id OR pdf_id=@id)+(SELECT COUNT(*) FROM dbo.skills WHERE media_id=@id)+(SELECT COUNT(*) FROM dbo.projects WHERE cover_id=@id)+(SELECT COUNT(*) FROM dbo.services WHERE media_id=@id)", tx)) {
                PortfolioDatabase.AddParam(references, "@id", DbType.Guid, id);
                if(Convert.ToInt32(await references.ExecuteScalarAsync(ct))>0) return Results.Conflict(new { error="This media is in use. Remove its content references before deleting it." });
            }
            await using (var clearPortrait = PortfolioDatabase.CreateCommand(db, "UPDATE dbo.public_profile SET portrait_media_id=NULL,portrait_alt=NULL WHERE portrait_media_id=@id", tx))
            {
                PortfolioDatabase.AddParam(clearPortrait, "@id", DbType.Guid, id);
                await clearPortrait.ExecuteNonQueryAsync(ct);
            }
            await using (var clearResume = PortfolioDatabase.CreateCommand(db, "UPDATE dbo.public_profile SET resume_media_id=NULL WHERE resume_media_id=@id", tx))
            {
                PortfolioDatabase.AddParam(clearResume, "@id", DbType.Guid, id);
                await clearResume.ExecuteNonQueryAsync(ct);
            }
            await using (var clearGallery = PortfolioDatabase.CreateCommand(db, "DELETE FROM dbo.project_media WHERE media_id=@id", tx))
            {
                PortfolioDatabase.AddParam(clearGallery, "@id", DbType.Guid, id);
                await clearGallery.ExecuteNonQueryAsync(ct);
            }
            await using (var clearAchievements = PortfolioDatabase.CreateCommand(db, "UPDATE dbo.achievements SET media_id=NULL WHERE media_id=@id", tx))
            {
                PortfolioDatabase.AddParam(clearAchievements, "@id", DbType.Guid, id);
                await clearAchievements.ExecuteNonQueryAsync(ct);
            }
            await using var delete = PortfolioDatabase.CreateCommand(db, "DELETE FROM dbo.media_assets WHERE id=@id", tx);
            PortfolioDatabase.AddParam(delete, "@id", DbType.Guid, id);
            if (await delete.ExecuteNonQueryAsync(ct) != 1) return Results.NotFound();
            await tx.CommitAsync(ct);
            return Results.NoContent();
        }));
    }

    private static bool ValidateProject(ProjectRequest item, out string slug)
    {
        slug = item.Slug?.Trim().ToLowerInvariant() ?? "";
        if (string.IsNullOrWhiteSpace(item.Title) || item.Title.Trim().Length > 300 ||
            string.IsNullOrEmpty(slug) || slug.Length > 200 || !SlugPattern().IsMatch(slug) ||
            item.ShortDescription?.Length > 1000 || item.Overview?.Length > 20000 ||
            item.ProblemStatement?.Length > 20000 || item.Solution?.Length > 20000 ||
            item.Contributions?.Length > 20000 || item.Architecture?.Length > 20000 ||
            item.Challenges?.Length > 20000 || item.LessonsLearned?.Length > 20000 ||
            item.ProjectType?.Trim().Length > 200 || item.ProjectState?.Trim().Length > 100 ||
            !IsValidOptionalUrl(item.RepositoryUrl) || !IsValidOptionalUrl(item.LiveDemoUrl) ||
            !IsValidStatus(item.Status))
            return false;
        if (item.Features is not null && item.Features.Any(f => f.Length > 1000)) return false;
        if (item.Technologies is not null && item.Technologies.Any(t => t.Length > 200)) return false;
        return true;
    }

    private static void BindProjectParameters(DbCommand cmd, ProjectRequest item, string slug)
    {
        PortfolioDatabase.AddParam(cmd, "@title", DbType.String, item.Title.Trim(), 300);
        PortfolioDatabase.AddParam(cmd, "@slug", DbType.String, slug, 200);
        PortfolioDatabase.AddParam(cmd, "@short", DbType.String, NullIfWhiteSpace(item.ShortDescription), 1000);
        PortfolioDatabase.AddParam(cmd, "@overview", DbType.String, NullIfWhiteSpace(item.Overview));
        PortfolioDatabase.AddParam(cmd, "@problem", DbType.String, NullIfWhiteSpace(item.ProblemStatement));
        PortfolioDatabase.AddParam(cmd, "@solution", DbType.String, NullIfWhiteSpace(item.Solution));
        PortfolioDatabase.AddParam(cmd, "@contributions", DbType.String, NullIfWhiteSpace(item.Contributions));
        PortfolioDatabase.AddParam(cmd, "@architecture", DbType.String, NullIfWhiteSpace(item.Architecture));
        PortfolioDatabase.AddParam(cmd, "@challenges", DbType.String, NullIfWhiteSpace(item.Challenges));
        PortfolioDatabase.AddParam(cmd, "@lessons", DbType.String, NullIfWhiteSpace(item.LessonsLearned));
        PortfolioDatabase.AddParam(cmd, "@type", DbType.String, NullIfWhiteSpace(item.ProjectType), 200);
        PortfolioDatabase.AddParam(cmd, "@state", DbType.String, NullIfWhiteSpace(item.ProjectState), 100);
        PortfolioDatabase.AddParam(cmd, "@repo", DbType.String, NullIfWhiteSpace(item.RepositoryUrl), 2048);
        PortfolioDatabase.AddParam(cmd, "@demo", DbType.String, NullIfWhiteSpace(item.LiveDemoUrl), 2048);
        PortfolioDatabase.AddParam(cmd, "@status", DbType.String, item.Status, 16);
        PortfolioDatabase.AddParam(cmd, "@featured", DbType.Boolean, item.Featured);
        PortfolioDatabase.AddParam(cmd, "@order", DbType.Int32, item.DisplayOrder);
    }

    private static async Task ReplaceProjectRelationsAsync(DbConnection db, DbTransaction tx, Guid projectId, string[]? features, string[]? technologies, CancellationToken ct)
    {
        await using (var delF = PortfolioDatabase.CreateCommand(db, "DELETE FROM dbo.project_features WHERE project_id=@id", tx))
        {
            PortfolioDatabase.AddParam(delF, "@id", DbType.Guid, projectId);
            await delF.ExecuteNonQueryAsync(ct);
        }
        await using (var delT = PortfolioDatabase.CreateCommand(db, "DELETE FROM dbo.project_technologies WHERE project_id=@id", tx))
        {
            PortfolioDatabase.AddParam(delT, "@id", DbType.Guid, projectId);
            await delT.ExecuteNonQueryAsync(ct);
        }
        if (features is not null)
        {
            var order = 10;
            foreach (var f in features.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()))
            {
                await using var ins = PortfolioDatabase.CreateCommand(db, "INSERT INTO dbo.project_features(id,project_id,content,display_order) VALUES (@fid,@pid,@content,@order)", tx);
                PortfolioDatabase.AddParam(ins, "@fid", DbType.Guid, Guid.NewGuid());
                PortfolioDatabase.AddParam(ins, "@pid", DbType.Guid, projectId);
                PortfolioDatabase.AddParam(ins, "@content", DbType.String, f, 1000);
                PortfolioDatabase.AddParam(ins, "@order", DbType.Int32, order);
                await ins.ExecuteNonQueryAsync(ct);
                order += 10;
            }
        }
        if (technologies is not null)
        {
            foreach (var tech in technologies.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                await using var ins = PortfolioDatabase.CreateCommand(db, "INSERT INTO dbo.project_technologies(project_id,name) VALUES (@pid,@name)", tx);
                PortfolioDatabase.AddParam(ins, "@pid", DbType.Guid, projectId);
                PortfolioDatabase.AddParam(ins, "@name", DbType.String, tech, 200);
                await ins.ExecuteNonQueryAsync(ct);
            }
        }
    }

    public sealed record ProfileRequest(string FullName, string BrandName, string? Headline, string? Tagline, string? Bio, string? Availability, string Status);
    public sealed record ProjectRequest(string Title, string Slug, string? ShortDescription, string? Overview, string? ProblemStatement, string? Solution, string? Contributions, string? Architecture, string? Challenges, string? LessonsLearned, string? ProjectType, string? ProjectState, string? RepositoryUrl, string? LiveDemoUrl, string Status, bool Featured, int DisplayOrder, string[]? Features, string[]? Technologies);
    public sealed record AchievementRequest(string Title, string? Description, string Status, int DisplayOrder, Guid? MediaId = null);
    public sealed record ExperienceRequest(string Title, string Organisation, string? Description, string Status, int DisplayOrder);
    public sealed record EducationRequest(string Qualification, string Institution, string? Description, string Status, int DisplayOrder,
        decimal? Cgpa = null, decimal CgpaScale = 10, int? CgpaSemester = null, bool ShowCgpa = false, bool ShowCgpaUpdatedDate = false)
    {
        public bool ValidPerformance() =>
            CgpaScale is > 0 and <= 999999.99m && CgpaScale.Scale <= 2 &&
            (Cgpa is decimal score ? score >= 0 && score <= CgpaScale && score.Scale <= 2 && CgpaSemester is null or > 0
                : CgpaSemester is null && !ShowCgpa && !ShowCgpaUpdatedDate);

        public void BindPerformance(DbCommand cmd)
        {
            PortfolioDatabase.AddParam(cmd,"@score",DbType.Decimal,Cgpa);
            PortfolioDatabase.AddParam(cmd,"@scale",DbType.Decimal,CgpaScale);
            PortfolioDatabase.AddParam(cmd,"@semester",DbType.Int32,CgpaSemester);
            PortfolioDatabase.AddParam(cmd,"@show",DbType.Boolean,ShowCgpa);
            PortfolioDatabase.AddParam(cmd,"@showDate",DbType.Boolean,ShowCgpaUpdatedDate);
        }
    }
}
