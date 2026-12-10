using Microsoft.AspNetCore.Antiforgery;
using Microsoft.Data.SqlClient;
using System.Data;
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

        RequireAdmin(app.MapGet("/api/admin/profile", async (IConfiguration config, CancellationToken ct) =>
        {
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var command = new SqlCommand("SELECT full_name,brand_name,headline,tagline,bio,availability,status FROM dbo.public_profile WHERE id=1", db);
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

        RequireAdmin(app.MapPut("/api/admin/profile", async (ProfileRequest item, HttpContext context, IConfiguration config, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (string.IsNullOrWhiteSpace(item.FullName) || item.FullName.Trim().Length > 200 ||
                string.IsNullOrWhiteSpace(item.BrandName) || item.BrandName.Trim().Length > 100 ||
                item.Headline?.Trim().Length > 300 || item.Tagline?.Trim().Length > 300 ||
                item.Bio?.Trim().Length > 10000 || item.Availability?.Trim().Length > 200 ||
                !IsValidStatus(item.Status))
                return Results.BadRequest();
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var command = new SqlCommand("UPDATE dbo.public_profile SET full_name=@full,brand_name=@brand,headline=@headline,tagline=@tagline,bio=@bio,availability=@availability,status=@status WHERE id=1", db);
            command.Parameters.Add("@full", SqlDbType.NVarChar, 200).Value = item.FullName.Trim();
            command.Parameters.Add("@brand", SqlDbType.NVarChar, 100).Value = item.BrandName.Trim();
            command.Parameters.Add("@headline", SqlDbType.NVarChar, 300).Value = (object?)NullIfWhiteSpace(item.Headline) ?? DBNull.Value;
            command.Parameters.Add("@tagline", SqlDbType.NVarChar, 300).Value = (object?)NullIfWhiteSpace(item.Tagline) ?? DBNull.Value;
            command.Parameters.Add("@bio", SqlDbType.NVarChar, -1).Value = (object?)NullIfWhiteSpace(item.Bio) ?? DBNull.Value;
            command.Parameters.Add("@availability", SqlDbType.NVarChar, 200).Value = (object?)NullIfWhiteSpace(item.Availability) ?? DBNull.Value;
            command.Parameters.Add("@status", SqlDbType.VarChar, 16).Value = item.Status;
            return await command.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapGet("/api/admin/projects/{projectId:guid}", async (Guid projectId, IConfiguration config, CancellationToken ct) =>
        {
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var command = new SqlCommand("SELECT id,title,slug,short_description,overview,problem_statement,solution,contributions,architecture,challenges,lessons_learned,project_type,project_state,repository_url,live_demo_url,status,featured,display_order,seo_title,seo_description FROM dbo.projects WHERE id=@id AND deleted_at IS NULL", db);
            command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = projectId;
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
            await using (var fCmd = new SqlCommand("SELECT content FROM dbo.project_features WHERE project_id=@id ORDER BY display_order,id", db))
            {
                fCmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = projectId;
                await using var fReader = await fCmd.ExecuteReaderAsync(ct);
                while (await fReader.ReadAsync(ct)) features.Add(fReader.GetString(0));
            }
            var technologies = new List<string>();
            await using (var tCmd = new SqlCommand("SELECT name FROM dbo.project_technologies WHERE project_id=@id ORDER BY name", db))
            {
                tCmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = projectId;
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

        RequireAdmin(app.MapPost("/api/admin/projects", async (ProjectRequest item, HttpContext context, IConfiguration config, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (!ValidateProject(item, out var slug)) return Results.BadRequest();
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            var id = Guid.NewGuid();
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var tx = (SqlTransaction)await db.BeginTransactionAsync(ct);
            await using (var dup = new SqlCommand("SELECT COUNT(*) FROM dbo.projects WHERE slug=@slug", db, tx))
            {
                dup.Parameters.Add("@slug", SqlDbType.VarChar, 200).Value = slug;
                if (Convert.ToInt32(await dup.ExecuteScalarAsync(ct)) > 0) return Results.Conflict(new { error = "Slug already exists." });
            }
            await using (var cmd = new SqlCommand("INSERT dbo.projects(id,title,slug,short_description,overview,problem_statement,solution,contributions,architecture,challenges,lessons_learned,project_type,project_state,repository_url,live_demo_url,status,featured,display_order) VALUES (@id,@title,@slug,@short,@overview,@problem,@solution,@contributions,@architecture,@challenges,@lessons,@type,@state,@repo,@demo,@status,@featured,@order)", db, tx))
            {
                cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
                BindProjectParameters(cmd, item, slug);
                await cmd.ExecuteNonQueryAsync(ct);
            }
            await ReplaceProjectRelationsAsync(db, tx, id, item.Features, item.Technologies, ct);
            await tx.CommitAsync(ct);
            return Results.Ok(new { id });
        }));

        RequireAdmin(app.MapPut("/api/admin/projects/{projectId:guid}", async (Guid projectId, ProjectRequest item, HttpContext context, IConfiguration config, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (!ValidateProject(item, out var slug)) return Results.BadRequest();
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var tx = (SqlTransaction)await db.BeginTransactionAsync(ct);
            await using (var dup = new SqlCommand("SELECT COUNT(*) FROM dbo.projects WHERE slug=@slug AND id<>@id", db, tx))
            {
                dup.Parameters.Add("@slug", SqlDbType.VarChar, 200).Value = slug;
                dup.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = projectId;
                if (Convert.ToInt32(await dup.ExecuteScalarAsync(ct)) > 0) return Results.Conflict(new { error = "Slug already exists." });
            }
            await using (var cmd = new SqlCommand("UPDATE dbo.projects SET title=@title,slug=@slug,short_description=@short,overview=@overview,problem_statement=@problem,solution=@solution,contributions=@contributions,architecture=@architecture,challenges=@challenges,lessons_learned=@lessons,project_type=@type,project_state=@state,repository_url=@repo,live_demo_url=@demo,status=@status,featured=@featured,display_order=@order WHERE id=@id AND deleted_at IS NULL", db, tx))
            {
                cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = projectId;
                BindProjectParameters(cmd, item, slug);
                if (await cmd.ExecuteNonQueryAsync(ct) != 1) return Results.NotFound();
            }
            await ReplaceProjectRelationsAsync(db, tx, projectId, item.Features, item.Technologies, ct);
            await tx.CommitAsync(ct);
            return Results.NoContent();
        }));

        RequireAdmin(app.MapDelete("/api/admin/projects/{projectId:guid}", async (Guid projectId, HttpContext context, IConfiguration config, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var cmd = new SqlCommand("UPDATE dbo.projects SET deleted_at=SYSUTCDATETIME() WHERE id=@id AND deleted_at IS NULL", db);
            cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = projectId;
            return await cmd.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapDelete("/api/admin/skills/{id:guid}", async (Guid id, HttpContext context, IConfiguration config, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var cmd = new SqlCommand("DELETE dbo.skills WHERE id=@id", db);
            cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
            return await cmd.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapGet("/api/admin/achievements", async (IConfiguration config, CancellationToken ct) =>
        {
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var cmd = new SqlCommand("SELECT id,title,description,status,display_order,media_id FROM dbo.achievements ORDER BY display_order,id", db);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            var items = new List<object>();
            while (await reader.ReadAsync(ct)) items.Add(new { id = reader.GetGuid(0), title = reader.GetString(1), description = reader.IsDBNull(2) ? null : reader.GetString(2), status = reader.GetString(3), displayOrder = reader.GetInt32(4), mediaId = reader.IsDBNull(5) ? (Guid?)null : reader.GetGuid(5) });
            return Results.Ok(items);
        }));

        RequireAdmin(app.MapPost("/api/admin/achievements", async (AchievementRequest item, HttpContext context, IConfiguration config, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (string.IsNullOrWhiteSpace(item.Title) || item.Title.Trim().Length > 300 || item.Description?.Length > 5000 || !IsValidStatus(item.Status)) return Results.BadRequest();
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            var id = Guid.NewGuid();
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            if (item.MediaId.HasValue)
            {
                await using var checkMedia = new SqlCommand("SELECT COUNT(*) FROM dbo.media_assets WHERE id=@media AND mime_type IN ('image/jpeg','image/png','image/webp')", db);
                checkMedia.Parameters.Add("@media", SqlDbType.UniqueIdentifier).Value = item.MediaId.Value;
                if (Convert.ToInt32(await checkMedia.ExecuteScalarAsync(ct)) != 1) return Results.BadRequest();
            }
            await using var cmd = new SqlCommand("INSERT dbo.achievements(id,title,description,status,display_order,media_id) VALUES (@id,@title,@desc,@status,@order,@media)", db);
            cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
            cmd.Parameters.Add("@title", SqlDbType.NVarChar, 300).Value = item.Title.Trim();
            cmd.Parameters.Add("@desc", SqlDbType.NVarChar, -1).Value = (object?)NullIfWhiteSpace(item.Description) ?? DBNull.Value;
            cmd.Parameters.Add("@status", SqlDbType.VarChar, 16).Value = item.Status;
            cmd.Parameters.Add("@order", SqlDbType.Int).Value = item.DisplayOrder;
            cmd.Parameters.Add("@media", SqlDbType.UniqueIdentifier).Value = (object?)item.MediaId ?? DBNull.Value;
            await cmd.ExecuteNonQueryAsync(ct);
            return Results.Ok(new { id });
        }));

        RequireAdmin(app.MapPut("/api/admin/achievements/{id:guid}", async (Guid id, AchievementRequest item, HttpContext context, IConfiguration config, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (string.IsNullOrWhiteSpace(item.Title) || item.Title.Trim().Length > 300 || item.Description?.Length > 5000 || !IsValidStatus(item.Status)) return Results.BadRequest();
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            if (item.MediaId.HasValue)
            {
                await using var checkMedia = new SqlCommand("SELECT COUNT(*) FROM dbo.media_assets WHERE id=@media AND mime_type IN ('image/jpeg','image/png','image/webp')", db);
                checkMedia.Parameters.Add("@media", SqlDbType.UniqueIdentifier).Value = item.MediaId.Value;
                if (Convert.ToInt32(await checkMedia.ExecuteScalarAsync(ct)) != 1) return Results.BadRequest();
            }
            await using var cmd = new SqlCommand("UPDATE dbo.achievements SET title=@title,description=@desc,status=@status,display_order=@order,media_id=@media WHERE id=@id", db);
            cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
            cmd.Parameters.Add("@title", SqlDbType.NVarChar, 300).Value = item.Title.Trim();
            cmd.Parameters.Add("@desc", SqlDbType.NVarChar, -1).Value = (object?)NullIfWhiteSpace(item.Description) ?? DBNull.Value;
            cmd.Parameters.Add("@status", SqlDbType.VarChar, 16).Value = item.Status;
            cmd.Parameters.Add("@order", SqlDbType.Int).Value = item.DisplayOrder;
            cmd.Parameters.Add("@media", SqlDbType.UniqueIdentifier).Value = (object?)item.MediaId ?? DBNull.Value;
            return await cmd.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapDelete("/api/admin/achievements/{id:guid}", async (Guid id, HttpContext context, IConfiguration config, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var cmd = new SqlCommand("DELETE dbo.achievements WHERE id=@id", db);
            cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
            return await cmd.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapGet("/api/admin/experiences", async (IConfiguration config, CancellationToken ct) =>
        {
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var cmd = new SqlCommand("SELECT id,title,organisation,description,status,display_order FROM dbo.experiences ORDER BY display_order,id", db);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            var items = new List<object>();
            while (await reader.ReadAsync(ct)) items.Add(new { id = reader.GetGuid(0), title = reader.GetString(1), organisation = reader.GetString(2), description = reader.IsDBNull(3) ? null : reader.GetString(3), status = reader.GetString(4), displayOrder = reader.GetInt32(5) });
            return Results.Ok(items);
        }));

        RequireAdmin(app.MapPost("/api/admin/experiences", async (ExperienceRequest item, HttpContext context, IConfiguration config, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (string.IsNullOrWhiteSpace(item.Title) || item.Title.Trim().Length > 300 || string.IsNullOrWhiteSpace(item.Organisation) || item.Organisation.Trim().Length > 300 || item.Description?.Length > 5000 || !IsValidStatus(item.Status)) return Results.BadRequest();
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            var id = Guid.NewGuid();
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var cmd = new SqlCommand("INSERT dbo.experiences(id,title,organisation,description,status,display_order) VALUES (@id,@title,@org,@desc,@status,@order)", db);
            cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
            cmd.Parameters.Add("@title", SqlDbType.NVarChar, 300).Value = item.Title.Trim();
            cmd.Parameters.Add("@org", SqlDbType.NVarChar, 300).Value = item.Organisation.Trim();
            cmd.Parameters.Add("@desc", SqlDbType.NVarChar, -1).Value = (object?)NullIfWhiteSpace(item.Description) ?? DBNull.Value;
            cmd.Parameters.Add("@status", SqlDbType.VarChar, 16).Value = item.Status;
            cmd.Parameters.Add("@order", SqlDbType.Int).Value = item.DisplayOrder;
            await cmd.ExecuteNonQueryAsync(ct);
            return Results.Ok(new { id });
        }));

        RequireAdmin(app.MapPut("/api/admin/experiences/{id:guid}", async (Guid id, ExperienceRequest item, HttpContext context, IConfiguration config, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (string.IsNullOrWhiteSpace(item.Title) || item.Title.Trim().Length > 300 || string.IsNullOrWhiteSpace(item.Organisation) || item.Organisation.Trim().Length > 300 || item.Description?.Length > 5000 || !IsValidStatus(item.Status)) return Results.BadRequest();
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var cmd = new SqlCommand("UPDATE dbo.experiences SET title=@title,organisation=@org,description=@desc,status=@status,display_order=@order WHERE id=@id", db);
            cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
            cmd.Parameters.Add("@title", SqlDbType.NVarChar, 300).Value = item.Title.Trim();
            cmd.Parameters.Add("@org", SqlDbType.NVarChar, 300).Value = item.Organisation.Trim();
            cmd.Parameters.Add("@desc", SqlDbType.NVarChar, -1).Value = (object?)NullIfWhiteSpace(item.Description) ?? DBNull.Value;
            cmd.Parameters.Add("@status", SqlDbType.VarChar, 16).Value = item.Status;
            cmd.Parameters.Add("@order", SqlDbType.Int).Value = item.DisplayOrder;
            return await cmd.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapDelete("/api/admin/experiences/{id:guid}", async (Guid id, HttpContext context, IConfiguration config, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var cmd = new SqlCommand("DELETE dbo.experiences WHERE id=@id", db);
            cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
            return await cmd.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapGet("/api/admin/education", async (IConfiguration config, CancellationToken ct) =>
        {
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var cmd = new SqlCommand("SELECT id,qualification,institution,description,status,display_order FROM dbo.education ORDER BY display_order,id", db);
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            var items = new List<object>();
            while (await reader.ReadAsync(ct)) items.Add(new { id = reader.GetGuid(0), qualification = reader.GetString(1), institution = reader.GetString(2), description = reader.IsDBNull(3) ? null : reader.GetString(3), status = reader.GetString(4), displayOrder = reader.GetInt32(5) });
            return Results.Ok(items);
        }));

        RequireAdmin(app.MapPost("/api/admin/education", async (EducationRequest item, HttpContext context, IConfiguration config, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (string.IsNullOrWhiteSpace(item.Qualification) || item.Qualification.Trim().Length > 300 || string.IsNullOrWhiteSpace(item.Institution) || item.Institution.Trim().Length > 300 || item.Description?.Length > 5000 || !IsValidStatus(item.Status)) return Results.BadRequest();
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            var id = Guid.NewGuid();
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var cmd = new SqlCommand("INSERT dbo.education(id,qualification,institution,description,status,display_order) VALUES (@id,@qual,@inst,@desc,@status,@order)", db);
            cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
            cmd.Parameters.Add("@qual", SqlDbType.NVarChar, 300).Value = item.Qualification.Trim();
            cmd.Parameters.Add("@inst", SqlDbType.NVarChar, 300).Value = item.Institution.Trim();
            cmd.Parameters.Add("@desc", SqlDbType.NVarChar, -1).Value = (object?)NullIfWhiteSpace(item.Description) ?? DBNull.Value;
            cmd.Parameters.Add("@status", SqlDbType.VarChar, 16).Value = item.Status;
            cmd.Parameters.Add("@order", SqlDbType.Int).Value = item.DisplayOrder;
            await cmd.ExecuteNonQueryAsync(ct);
            return Results.Ok(new { id });
        }));

        RequireAdmin(app.MapPut("/api/admin/education/{id:guid}", async (Guid id, EducationRequest item, HttpContext context, IConfiguration config, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            if (string.IsNullOrWhiteSpace(item.Qualification) || item.Qualification.Trim().Length > 300 || string.IsNullOrWhiteSpace(item.Institution) || item.Institution.Trim().Length > 300 || item.Description?.Length > 5000 || !IsValidStatus(item.Status)) return Results.BadRequest();
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var cmd = new SqlCommand("UPDATE dbo.education SET qualification=@qual,institution=@inst,description=@desc,status=@status,display_order=@order WHERE id=@id", db);
            cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
            cmd.Parameters.Add("@qual", SqlDbType.NVarChar, 300).Value = item.Qualification.Trim();
            cmd.Parameters.Add("@inst", SqlDbType.NVarChar, 300).Value = item.Institution.Trim();
            cmd.Parameters.Add("@desc", SqlDbType.NVarChar, -1).Value = (object?)NullIfWhiteSpace(item.Description) ?? DBNull.Value;
            cmd.Parameters.Add("@status", SqlDbType.VarChar, 16).Value = item.Status;
            cmd.Parameters.Add("@order", SqlDbType.Int).Value = item.DisplayOrder;
            return await cmd.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapDelete("/api/admin/education/{id:guid}", async (Guid id, HttpContext context, IConfiguration config, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var cmd = new SqlCommand("DELETE dbo.education WHERE id=@id", db);
            cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
            return await cmd.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
        }));

        RequireAdmin(app.MapDelete("/api/admin/media/{id:guid}", async (Guid id, HttpContext context, IConfiguration config, IAntiforgery antiforgery, CancellationToken ct) =>
        {
            if (!await ValidateCsrfAsync(context, antiforgery)) return Results.BadRequest();
            var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
            await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
            await using var tx = (SqlTransaction)await db.BeginTransactionAsync(ct);
            await using (var references = new SqlCommand("SELECT (SELECT COUNT(*) FROM dbo.public_profile WHERE portrait_media_id=@id OR resume_media_id=@id)+(SELECT COUNT(*) FROM dbo.project_media WHERE media_id=@id)+(SELECT COUNT(*) FROM dbo.achievements WHERE media_id=@id OR pdf_id=@id)+(SELECT COUNT(*) FROM dbo.skills WHERE media_id=@id)+(SELECT COUNT(*) FROM dbo.projects WHERE cover_id=@id)+(SELECT COUNT(*) FROM dbo.services WHERE media_id=@id)", db, tx)) {
                references.Parameters.AddWithValue("@id",id);
                if(Convert.ToInt32(await references.ExecuteScalarAsync(ct))>0) return Results.Conflict(new { error="This media is in use. Remove its content references before deleting it." });
            }
            await using (var clearPortrait = new SqlCommand("UPDATE dbo.public_profile SET portrait_media_id=NULL,portrait_alt=NULL WHERE portrait_media_id=@id", db, tx))
            {
                clearPortrait.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
                await clearPortrait.ExecuteNonQueryAsync(ct);
            }
            await using (var clearResume = new SqlCommand("UPDATE dbo.public_profile SET resume_media_id=NULL WHERE resume_media_id=@id", db, tx))
            {
                clearResume.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
                await clearResume.ExecuteNonQueryAsync(ct);
            }
            await using (var clearGallery = new SqlCommand("DELETE dbo.project_media WHERE media_id=@id", db, tx))
            {
                clearGallery.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
                await clearGallery.ExecuteNonQueryAsync(ct);
            }
            await using (var clearAchievements = new SqlCommand("UPDATE dbo.achievements SET media_id=NULL WHERE media_id=@id", db, tx))
            {
                clearAchievements.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
                await clearAchievements.ExecuteNonQueryAsync(ct);
            }
            await using var delete = new SqlCommand("DELETE dbo.media_assets WHERE id=@id", db, tx);
            delete.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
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

    private static void BindProjectParameters(SqlCommand cmd, ProjectRequest item, string slug)
    {
        cmd.Parameters.Add("@title", SqlDbType.NVarChar, 300).Value = item.Title.Trim();
        cmd.Parameters.Add("@slug", SqlDbType.VarChar, 200).Value = slug;
        cmd.Parameters.Add("@short", SqlDbType.NVarChar, 1000).Value = (object?)NullIfWhiteSpace(item.ShortDescription) ?? DBNull.Value;
        cmd.Parameters.Add("@overview", SqlDbType.NVarChar, -1).Value = (object?)NullIfWhiteSpace(item.Overview) ?? DBNull.Value;
        cmd.Parameters.Add("@problem", SqlDbType.NVarChar, -1).Value = (object?)NullIfWhiteSpace(item.ProblemStatement) ?? DBNull.Value;
        cmd.Parameters.Add("@solution", SqlDbType.NVarChar, -1).Value = (object?)NullIfWhiteSpace(item.Solution) ?? DBNull.Value;
        cmd.Parameters.Add("@contributions", SqlDbType.NVarChar, -1).Value = (object?)NullIfWhiteSpace(item.Contributions) ?? DBNull.Value;
        cmd.Parameters.Add("@architecture", SqlDbType.NVarChar, -1).Value = (object?)NullIfWhiteSpace(item.Architecture) ?? DBNull.Value;
        cmd.Parameters.Add("@challenges", SqlDbType.NVarChar, -1).Value = (object?)NullIfWhiteSpace(item.Challenges) ?? DBNull.Value;
        cmd.Parameters.Add("@lessons", SqlDbType.NVarChar, -1).Value = (object?)NullIfWhiteSpace(item.LessonsLearned) ?? DBNull.Value;
        cmd.Parameters.Add("@type", SqlDbType.NVarChar, 200).Value = (object?)NullIfWhiteSpace(item.ProjectType) ?? DBNull.Value;
        cmd.Parameters.Add("@state", SqlDbType.NVarChar, 100).Value = (object?)NullIfWhiteSpace(item.ProjectState) ?? DBNull.Value;
        cmd.Parameters.Add("@repo", SqlDbType.NVarChar, 2048).Value = (object?)NullIfWhiteSpace(item.RepositoryUrl) ?? DBNull.Value;
        cmd.Parameters.Add("@demo", SqlDbType.NVarChar, 2048).Value = (object?)NullIfWhiteSpace(item.LiveDemoUrl) ?? DBNull.Value;
        cmd.Parameters.Add("@status", SqlDbType.VarChar, 16).Value = item.Status;
        cmd.Parameters.Add("@featured", SqlDbType.Bit).Value = item.Featured;
        cmd.Parameters.Add("@order", SqlDbType.Int).Value = item.DisplayOrder;
    }

    private static async Task ReplaceProjectRelationsAsync(SqlConnection db, SqlTransaction tx, Guid projectId, string[]? features, string[]? technologies, CancellationToken ct)
    {
        await using (var delF = new SqlCommand("DELETE dbo.project_features WHERE project_id=@id", db, tx))
        {
            delF.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = projectId;
            await delF.ExecuteNonQueryAsync(ct);
        }
        await using (var delT = new SqlCommand("DELETE dbo.project_technologies WHERE project_id=@id", db, tx))
        {
            delT.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = projectId;
            await delT.ExecuteNonQueryAsync(ct);
        }
        if (features is not null)
        {
            var order = 10;
            foreach (var f in features.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()))
            {
                await using var ins = new SqlCommand("INSERT dbo.project_features(id,project_id,content,display_order) VALUES (@fid,@pid,@content,@order)", db, tx);
                ins.Parameters.Add("@fid", SqlDbType.UniqueIdentifier).Value = Guid.NewGuid();
                ins.Parameters.Add("@pid", SqlDbType.UniqueIdentifier).Value = projectId;
                ins.Parameters.Add("@content", SqlDbType.NVarChar, 1000).Value = f;
                ins.Parameters.Add("@order", SqlDbType.Int).Value = order;
                await ins.ExecuteNonQueryAsync(ct);
                order += 10;
            }
        }
        if (technologies is not null)
        {
            foreach (var tech in technologies.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                await using var ins = new SqlCommand("INSERT dbo.project_technologies(project_id,name) VALUES (@pid,@name)", db, tx);
                ins.Parameters.Add("@pid", SqlDbType.UniqueIdentifier).Value = projectId;
                ins.Parameters.Add("@name", SqlDbType.NVarChar, 200).Value = tech;
                await ins.ExecuteNonQueryAsync(ct);
            }
        }
    }

    public sealed record ProfileRequest(string FullName, string BrandName, string? Headline, string? Tagline, string? Bio, string? Availability, string Status);
    public sealed record ProjectRequest(string Title, string Slug, string? ShortDescription, string? Overview, string? ProblemStatement, string? Solution, string? Contributions, string? Architecture, string? Challenges, string? LessonsLearned, string? ProjectType, string? ProjectState, string? RepositoryUrl, string? LiveDemoUrl, string Status, bool Featured, int DisplayOrder, string[]? Features, string[]? Technologies);
    public sealed record AchievementRequest(string Title, string? Description, string Status, int DisplayOrder, Guid? MediaId = null);
    public sealed record ExperienceRequest(string Title, string Organisation, string? Description, string Status, int DisplayOrder);
    public sealed record EducationRequest(string Qualification, string Institution, string? Description, string Status, int DisplayOrder);
}
