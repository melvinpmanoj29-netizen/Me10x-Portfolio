using Microsoft.Data.SqlClient;
using System.Data;
using System.Text.Json;
using System.Threading.RateLimiting;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;
using Portfolio.Api.Admin;
using Portfolio.Api.Security;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using System.Xml.Linq;
using System.Text.Encodings.Web;
using Portfolio.Api.Seo;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddProblemDetails();
builder.Services.AddHttpClient();
var protection = builder.Services.AddDataProtection();
// Development CLI and API share the Windows user's default protected key ring.
if (builder.Environment.IsDevelopment()) protection.SetApplicationName(ProtectedKeyRing.ApplicationName);
// The integration harness uses an isolated temporary key ring; production cannot opt into it.
if (builder.Environment.IsEnvironment("Testing") && builder.Configuration["AuthTestKeyDirectory"] is { Length: > 0 } testKeyDirectory)
    protection.PersistKeysToFileSystem(new DirectoryInfo(testKeyDirectory)).SetApplicationName("ME10X.LocalIntegrationTests");
else if (!string.IsNullOrWhiteSpace(builder.Configuration["Security:KeyRingDirectory"]))
{
    var certificate = ProtectedKeyRing.LoadCertificate(builder.Configuration["Security:KeyCertificatePath"], builder.Configuration["Security:KeyCertificatePassword"]);
    ProtectedKeyRing.Configure(protection, builder.Configuration["Security:KeyRingDirectory"], certificate);
}
builder.Services.AddSingleton<MfaSecrets>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options => { options.Cookie.HttpOnly = true; options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always; options.Cookie.SameSite = SameSiteMode.Strict; options.ExpireTimeSpan = TimeSpan.FromHours(1); options.SlidingExpiration = false; options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; }; options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; }; options.Events.OnValidatePrincipal = async context => {
    var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier); var version = context.Principal?.FindFirstValue("session_version"); var cs = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>().GetConnectionString("Portfolio");
    if (!AdminAccessControl.IsAdminPrincipal(context.Principal) || !Guid.TryParse(id, out var userId) || !int.TryParse(version, out var sessionVersion) || string.IsNullOrWhiteSpace(cs)) { context.RejectPrincipal(); return; }
    try { await using var db = new SqlConnection(cs); await db.OpenAsync(context.HttpContext.RequestAborted); await using var command = new SqlCommand("SELECT COUNT(*) FROM dbo.admin_users WHERE id=@id AND enabled=1 AND session_version=@version", db); command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = userId; command.Parameters.Add("@version", SqlDbType.Int).Value = sessionVersion; if (Convert.ToInt32(await command.ExecuteScalarAsync(context.HttpContext.RequestAborted)) != 1) context.RejectPrincipal(); } catch (SqlException) { context.RejectPrincipal(); }
}; });
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AdminAccessControl.AdminPolicyName, policy => policy.RequireAuthenticatedUser().RequireRole(AdminAccessControl.AdminRole));
builder.Services.AddAntiforgery(options => { options.HeaderName = "X-CSRF-TOKEN"; options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always; options.Cookie.SameSite = SameSiteMode.Strict; });
builder.Services.AddRateLimiter(options => {
    // Use only the connection address; forwarded headers require explicit trusted-proxy configuration.
    static string ClientKey(HttpContext context) => context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown";
    options.AddPolicy("contact-challenge", context => RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 120, Window = TimeSpan.FromHours(1), QueueLimit = 0 }));
    options.AddPolicy("contact", context => RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromHours(1), QueueLimit = 0 }));
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(ClientKey(context), _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(15), QueueLimit = 0 }));
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});
var app = builder.Build();
// Use a real password-hash verification for unknown accounts to reduce account-enumeration timing differences.
var dummyUserId = Guid.Empty.ToString();
var dummyPasswordHash = new PasswordHasher<string>().HashPassword(dummyUserId, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
app.UseExceptionHandler();
if (!app.Environment.IsDevelopment()) app.UseHttpsRedirection();
var frontendDirectory = builder.Configuration["Frontend:DistDirectory"];
if (!string.IsNullOrWhiteSpace(frontendDirectory) && Path.IsPathFullyQualified(frontendDirectory) && Directory.Exists(Path.Combine(frontendDirectory, "assets")))
    app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(Path.Combine(frontendDirectory, "assets")), RequestPath = "/assets" });
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();
app.Use(async (context, next) =>
{
    var normalizedPath = AdminAccessControl.NormalizePath(context.Request.Path.Value);
    if (AdminAccessControl.IsAdminApiPath(normalizedPath))
    {
        context.Response.Headers.CacheControl = "no-store";
        if (context.User.Identity?.IsAuthenticated != true)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
        if (!AdminAccessControl.IsAdminPrincipal(context.User))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
    }
    else if (AdminAccessControl.IsAdminShellPath(normalizedPath) && !AdminAccessControl.IsAdminPrincipal(context.User))
    {
        context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        context.Response.Headers.CacheControl = "no-store";
        var notFound = await PublicSeoPages.NotFoundAsync(context, app.Configuration, context.RequestAborted);
        await notFound.ExecuteAsync(context);
        return;
    }
    await next(context);
});

app.MapGet("/api/auth/csrf", (HttpContext context, Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery) => Results.Ok(new { token = antiforgery.GetAndStoreTokens(context).RequestToken }));
app.MapPost("/api/auth/login", async (LoginRequest request, HttpContext context, IConfiguration config, Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery, CancellationToken ct) =>
{
    // Fail closed outside local Development loopback or Testing.
    var testLogin = app.Environment.IsEnvironment("Testing") && config.GetValue<bool>("ExperimentalAdminLogin");
    var localDevelopment = app.Environment.IsDevelopment() && context.Connection.RemoteIpAddress is { } remote && System.Net.IPAddress.IsLoopback(remote);
    if (!testLogin && !localDevelopment) return Results.StatusCode(503);
    try { await antiforgery.ValidateRequestAsync(context); } catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException) { return Results.BadRequest(); }
    if (string.IsNullOrWhiteSpace(request.Email) || request.Email.Length > 254 || string.IsNullOrEmpty(request.Password) || request.Password.Length > 1024) return Results.Unauthorized();
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrEmpty(cs)) return Results.StatusCode(503);
    await using var connection = new SqlConnection(cs); await connection.OpenAsync(ct);
    await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(ct);
    await using var command = new SqlCommand("SELECT id,password_hash,session_version,locked_until FROM dbo.admin_users WITH (UPDLOCK,ROWLOCK) WHERE email=@email AND enabled=1", connection, transaction);
    command.Parameters.Add("@email", SqlDbType.NVarChar, 254).Value = request.Email.Trim();
    await using var reader = await command.ExecuteReaderAsync(ct);
    if (!await reader.ReadAsync(ct)) { await reader.DisposeAsync(); _ = new PasswordHasher<string>().VerifyHashedPassword(dummyUserId, dummyPasswordHash, request.Password); await transaction.RollbackAsync(ct); return Results.Unauthorized(); }
    var id = reader.GetGuid(0).ToString(); var hash = reader.GetString(1); var version = reader.GetInt32(2); var locked = !reader.IsDBNull(3) && reader.GetDateTime(3) > DateTime.UtcNow;
    await reader.DisposeAsync();
    var passwordResult = new PasswordHasher<string>().VerifyHashedPassword(id, hash, request.Password);
    if (locked) { await transaction.RollbackAsync(ct); return Results.Unauthorized(); }
    if (passwordResult == PasswordVerificationResult.Failed) {
        await using var failure = new SqlCommand("UPDATE dbo.admin_users SET failed_attempts=CASE WHEN locked_until IS NOT NULL AND locked_until <= SYSUTCDATETIME() THEN 1 ELSE failed_attempts+1 END, locked_until=CASE WHEN (CASE WHEN locked_until IS NOT NULL AND locked_until <= SYSUTCDATETIME() THEN 1 ELSE failed_attempts+1 END)>=5 THEN DATEADD(minute,15,SYSUTCDATETIME()) ELSE NULL END WHERE id=@id", connection, transaction); failure.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = Guid.Parse(id); await failure.ExecuteNonQueryAsync(ct); await transaction.CommitAsync(ct); return Results.Unauthorized();
    }
    await using (var reset = new SqlCommand("UPDATE dbo.admin_users SET failed_attempts=0,locked_until=NULL,password_hash=COALESCE(@rehash,password_hash) WHERE id=@id", connection, transaction)) { reset.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = Guid.Parse(id); reset.Parameters.Add("@rehash", SqlDbType.NVarChar, 1024).Value = passwordResult == PasswordVerificationResult.SuccessRehashNeeded ? new PasswordHasher<string>().HashPassword(id, request.Password) : DBNull.Value; await reset.ExecuteNonQueryAsync(ct); }
    await transaction.CommitAsync(ct);
    var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier,id), new Claim("session_version",version.ToString(System.Globalization.CultureInfo.InvariantCulture)), new Claim(ClaimTypes.Role,"Admin")], CookieAuthenticationDefaults.AuthenticationScheme));
    await context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal); return Results.NoContent();
}).RequireRateLimiting("login");
app.MapGet("/api/auth/session", (HttpContext context, ClaimsPrincipal user) =>
{
    context.Response.Headers.CacheControl = "no-store";
    return Results.Ok(new { authenticated = user.Identity?.IsAuthenticated == true && user.IsInRole("Admin") });
}).RequireAuthorization(policy => policy.RequireRole("Admin"));
app.MapPost("/api/auth/logout", async (HttpContext context, IConfiguration config, Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery, CancellationToken ct) =>
{
    try { await antiforgery.ValidateRequestAsync(context); } catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException) { return Results.BadRequest(); }
    if (!Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var adminId)) return Results.Unauthorized();
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
    await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
    await using var command = new SqlCommand("UPDATE dbo.admin_users SET session_version=session_version+1 WHERE id=@id AND enabled=1", db); command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = adminId;
    if (await command.ExecuteNonQueryAsync(ct) != 1) return Results.Unauthorized();
    await context.SignOutAsync(); return Results.NoContent();
}).RequireAuthorization(AdminAccessControl.AdminPolicyName);

app.MapGet("/api/admin/profile/portrait", async (IConfiguration config, CancellationToken ct) =>
{
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
    await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
    await using var command = new SqlCommand("SELECT portrait_media_id,portrait_alt,portrait_visible,portrait_position_x,portrait_position_y,portrait_layout FROM dbo.public_profile WHERE id=1", db);
    await using var reader = await command.ExecuteReaderAsync(ct);
    if (!await reader.ReadAsync(ct)) return Results.NotFound();
    return Results.Ok(new { mediaId = reader.IsDBNull(0) ? (Guid?)null : reader.GetGuid(0), alt = reader.IsDBNull(1) ? null : reader.GetString(1), visible = reader.GetBoolean(2), positionX = reader.GetByte(3), positionY = reader.GetByte(4), layout = reader.GetString(5) });
}).RequireAuthorization(policy => policy.RequireRole("Admin"));
app.MapPut("/api/admin/profile/portrait", async (PortraitRequest item, HttpContext context, IConfiguration config, Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery, CancellationToken ct) =>
{
    try { await antiforgery.ValidateRequestAsync(context); } catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException) { return Results.BadRequest(); }
    if (item.PositionX is < 0 or > 100 || item.PositionY is < 0 or > 100 || item.Layout is not ("editorial" or "framed") || item.Alt?.Length > 500 || (item.MediaId.HasValue && string.IsNullOrWhiteSpace(item.Alt))) return Results.BadRequest();
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
    await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
    await using var command = new SqlCommand("UPDATE dbo.public_profile SET portrait_media_id=@media,portrait_alt=@alt,portrait_visible=@visible,portrait_position_x=@x,portrait_position_y=@y,portrait_layout=@layout WHERE id=1 AND (@media IS NULL OR EXISTS (SELECT 1 FROM dbo.media_assets WHERE id=@media AND status='published' AND mime_type IN ('image/jpeg','image/png','image/webp')))", db);
    command.Parameters.Add("@media", SqlDbType.UniqueIdentifier).Value = (object?)item.MediaId ?? DBNull.Value;
    command.Parameters.Add("@alt", SqlDbType.NVarChar, 500).Value = (object?)item.Alt?.Trim() ?? DBNull.Value;
    command.Parameters.Add("@visible", SqlDbType.Bit).Value = item.Visible; command.Parameters.Add("@x", SqlDbType.TinyInt).Value = item.PositionX; command.Parameters.Add("@y", SqlDbType.TinyInt).Value = item.PositionY; command.Parameters.Add("@layout", SqlDbType.VarChar, 20).Value = item.Layout;
    return await command.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.BadRequest();
}).RequireAuthorization(policy => policy.RequireRole("Admin"));
app.MapGet("/api/admin/profile/resume", async (IConfiguration config, CancellationToken ct) =>
{
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
    await using var db = new SqlConnection(cs); await db.OpenAsync(ct); await using var command = new SqlCommand("SELECT resume_media_id FROM dbo.public_profile WHERE id=1", db); await using var reader = await command.ExecuteReaderAsync(ct);
    if (!await reader.ReadAsync(ct)) return Results.NotFound(); return Results.Ok(new { mediaId = reader.IsDBNull(0) ? (Guid?)null : reader.GetGuid(0) });
}).RequireAuthorization(policy => policy.RequireRole("Admin"));
app.MapPut("/api/admin/profile/resume", async (ResumeRequest item, HttpContext context, IConfiguration config, Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery, CancellationToken ct) =>
{
    try { await antiforgery.ValidateRequestAsync(context); } catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException) { return Results.BadRequest(); }
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
    await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
    await using var command = new SqlCommand("UPDATE dbo.public_profile SET resume_media_id=@media WHERE id=1 AND (@media IS NULL OR EXISTS (SELECT 1 FROM dbo.media_assets WHERE id=@media AND status='published' AND mime_type='application/pdf'))", db);
    command.Parameters.Add("@media", SqlDbType.UniqueIdentifier).Value = (object?)item.MediaId ?? DBNull.Value;
    return await command.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.BadRequest();
}).RequireAuthorization(policy => policy.RequireRole("Admin"));
app.MapGet("/api/admin/projects", async (IConfiguration config, CancellationToken ct) =>
{
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
    await using var db = new SqlConnection(cs); await db.OpenAsync(ct); await using var command = new SqlCommand("SELECT id,title,status,seo_title,seo_description FROM dbo.projects WHERE deleted_at IS NULL ORDER BY display_order,id", db); await using var reader = await command.ExecuteReaderAsync(ct); var items = new List<object>();
    while (await reader.ReadAsync(ct)) items.Add(new { id = reader.GetGuid(0), title = reader.GetString(1), status = reader.GetString(2), seoTitle = reader.IsDBNull(3) ? null : reader.GetString(3), seoDescription = reader.IsDBNull(4) ? null : reader.GetString(4) }); return Results.Ok(items);
}).RequireAuthorization(policy => policy.RequireRole("Admin"));
app.MapPut("/api/admin/projects/{projectId:guid}/seo", async (Guid projectId, ProjectSeoRequest item, HttpContext context, IConfiguration config, Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery, CancellationToken ct) =>
{
    try { await antiforgery.ValidateRequestAsync(context); } catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException) { return Results.BadRequest(); }
    if (item.Title?.Length > 200 || item.Description?.Length > 500) return Results.BadRequest();
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503); await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
    await using var command = new SqlCommand("UPDATE dbo.projects SET seo_title=@title,seo_description=@description WHERE id=@id AND deleted_at IS NULL", db);
    command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = projectId; command.Parameters.Add("@title", SqlDbType.NVarChar, 200).Value = string.IsNullOrWhiteSpace(item.Title) ? DBNull.Value : item.Title.Trim(); command.Parameters.Add("@description", SqlDbType.NVarChar, 500).Value = string.IsNullOrWhiteSpace(item.Description) ? DBNull.Value : item.Description.Trim();
    return await command.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
}).RequireAuthorization(policy => policy.RequireRole("Admin"));
app.MapGet("/api/admin/projects/{projectId:guid}/media", async (Guid projectId, IConfiguration config, CancellationToken ct) =>
{
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
    await using var db = new SqlConnection(cs); await db.OpenAsync(ct); await using var command = new SqlCommand("SELECT pm.media_id,m.original_name,m.status,pm.display_order FROM dbo.project_media pm JOIN dbo.media_assets m ON m.id=pm.media_id WHERE pm.project_id=@project ORDER BY pm.display_order,pm.media_id", db);
    command.Parameters.Add("@project", SqlDbType.UniqueIdentifier).Value = projectId; await using var reader = await command.ExecuteReaderAsync(ct); var items = new List<object>();
    while (await reader.ReadAsync(ct)) items.Add(new { mediaId = reader.GetGuid(0), name = reader.GetString(1), status = reader.GetString(2), displayOrder = reader.GetInt32(3) }); return Results.Ok(items);
}).RequireAuthorization(policy => policy.RequireRole("Admin"));
app.MapPut("/api/admin/projects/{projectId:guid}/media/{mediaId:guid}", async (Guid projectId, Guid mediaId, GalleryRequest item, HttpContext context, IConfiguration config, Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery, CancellationToken ct) =>
{
    try { await antiforgery.ValidateRequestAsync(context); } catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException) { return Results.BadRequest(); }
    if (item.DisplayOrder is < 0 or > 10000) return Results.BadRequest();
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503); await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
    await using var tx = (SqlTransaction)await db.BeginTransactionAsync(IsolationLevel.Serializable, ct);
    await using var command = new SqlCommand("IF EXISTS (SELECT 1 FROM dbo.projects WHERE id=@project AND deleted_at IS NULL) AND EXISTS (SELECT 1 FROM dbo.media_assets WHERE id=@media AND status='published' AND mime_type IN ('image/jpeg','image/png','image/webp') AND LEN(LTRIM(RTRIM(COALESCE(alt_text,''))))>0) BEGIN IF EXISTS (SELECT 1 FROM dbo.project_media WHERE project_id=@project AND media_id=@media) UPDATE dbo.project_media SET display_order=@display WHERE project_id=@project AND media_id=@media; ELSE INSERT dbo.project_media(project_id,media_id,display_order) VALUES (@project,@media,@display); SELECT 1; END ELSE SELECT 0", db, tx);
    command.Parameters.Add("@project", SqlDbType.UniqueIdentifier).Value = projectId; command.Parameters.Add("@media", SqlDbType.UniqueIdentifier).Value = mediaId; command.Parameters.Add("@display", SqlDbType.Int).Value = item.DisplayOrder;
    var success = Convert.ToInt32(await command.ExecuteScalarAsync(ct)) == 1; await tx.CommitAsync(ct); return success ? Results.NoContent() : Results.BadRequest();
}).RequireAuthorization(policy => policy.RequireRole("Admin"));
app.MapDelete("/api/admin/projects/{projectId:guid}/media/{mediaId:guid}", async (Guid projectId, Guid mediaId, HttpContext context, IConfiguration config, Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery, CancellationToken ct) =>
{
    try { await antiforgery.ValidateRequestAsync(context); } catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException) { return Results.BadRequest(); }
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503); await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
    await using var command = new SqlCommand("DELETE dbo.project_media WHERE project_id=@project AND media_id=@media", db); command.Parameters.Add("@project", SqlDbType.UniqueIdentifier).Value = projectId; command.Parameters.Add("@media", SqlDbType.UniqueIdentifier).Value = mediaId;
    return await command.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
}).RequireAuthorization(policy => policy.RequireRole("Admin"));

app.MapGet("/api/admin/skills", async (IConfiguration config, CancellationToken ct) =>
{
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
    await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
    await using var command = new SqlCommand("SELECT id,name,description,is_learning,status,display_order FROM dbo.skills ORDER BY display_order,id", db);
    await using var reader = await command.ExecuteReaderAsync(ct); var items = new List<object>();
    while (await reader.ReadAsync(ct)) items.Add(new { id = reader.GetGuid(0), name = reader.GetString(1), description = reader.IsDBNull(2) ? null : reader.GetString(2), isLearning = reader.GetBoolean(3), status = reader.GetString(4), displayOrder = reader.GetInt32(5) });
    return Results.Ok(items);
}).RequireAuthorization(policy => policy.RequireRole("Admin"));
app.MapPost("/api/admin/skills", async (SkillRequest item, HttpContext context, IConfiguration config, Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery, CancellationToken ct) =>
{
    try { await antiforgery.ValidateRequestAsync(context); } catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException) { return Results.BadRequest(); }
    if (string.IsNullOrWhiteSpace(item.Name) || item.Name.Trim().Length > 200 || item.Description?.Length > 5000 || item.Status is not ("draft" or "published" or "archived")) return Results.BadRequest();
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
    var id = Guid.NewGuid(); await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
    await using var command = new SqlCommand("INSERT dbo.skills(id,name,description,is_learning,status,display_order) VALUES (@id,@name,@description,@learning,@status,@display)", db);
    command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id; command.Parameters.Add("@name", SqlDbType.NVarChar, 200).Value = item.Name.Trim(); command.Parameters.Add("@description", SqlDbType.NVarChar, -1).Value = (object?)item.Description ?? DBNull.Value; command.Parameters.Add("@learning", SqlDbType.Bit).Value = item.IsLearning; command.Parameters.Add("@status", SqlDbType.VarChar, 16).Value = item.Status; command.Parameters.Add("@display", SqlDbType.Int).Value = item.DisplayOrder;
    await command.ExecuteNonQueryAsync(ct); return Results.Ok(new { id });
}).RequireAuthorization(policy => policy.RequireRole("Admin"));
app.MapPut("/api/admin/skills/{id:guid}", async (Guid id, SkillRequest item, HttpContext context, IConfiguration config, Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery, CancellationToken ct) =>
{
    try { await antiforgery.ValidateRequestAsync(context); } catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException) { return Results.BadRequest(); }
    if (string.IsNullOrWhiteSpace(item.Name) || item.Name.Trim().Length > 200 || item.Description?.Length > 5000 || item.Status is not ("draft" or "published" or "archived")) return Results.BadRequest();
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
    await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
    await using var command = new SqlCommand("UPDATE dbo.skills SET name=@name,description=@description,is_learning=@learning,status=@status,display_order=@display WHERE id=@id", db);
    command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id; command.Parameters.Add("@name", SqlDbType.NVarChar, 200).Value = item.Name.Trim(); command.Parameters.Add("@description", SqlDbType.NVarChar, -1).Value = (object?)item.Description ?? DBNull.Value; command.Parameters.Add("@learning", SqlDbType.Bit).Value = item.IsLearning; command.Parameters.Add("@status", SqlDbType.VarChar, 16).Value = item.Status; command.Parameters.Add("@display", SqlDbType.Int).Value = item.DisplayOrder;
    return await command.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
}).RequireAuthorization(policy => policy.RequireRole("Admin"));
app.MapPost("/api/admin/media", async (HttpContext context, IConfiguration config, Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery, CancellationToken ct) =>
{
    try { await antiforgery.ValidateRequestAsync(context); } catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException) { return Results.BadRequest(); }
    if (!context.Request.HasFormContentType || context.Request.ContentLength is null or > 5300000) return Results.BadRequest();
    var form = await context.Request.ReadFormAsync(ct); var file = form.Files.GetFile("file");
    if (form.Files.Count != 1 || file is null || file.Length is < 1 or > 5242880) return Results.BadRequest();
    using var buffer = new MemoryStream(); await file.CopyToAsync(buffer, ct); var bytes = buffer.ToArray();
    var type = MediaSignatures.Identify(bytes);
    if (type is null) return Results.BadRequest();
    var name = Path.GetFileName(file.FileName); if (string.IsNullOrWhiteSpace(name) || name.Length > 255) return Results.BadRequest();
    if (!MediaValidation.IsValid(bytes,type,name)) return Results.BadRequest(new { error="Invalid or unsupported file structure or filename extension." });
    var alt = form["altText"].ToString(); if (alt.Length > 500) return Results.BadRequest();
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
    var id = Guid.NewGuid(); await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
    await using var command = new SqlCommand("INSERT dbo.media_assets(id,original_name,mime_type,alt_text,content,status) VALUES (@id,@name,@type,@alt,@content,'draft')", db);
    command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id; command.Parameters.Add("@name", SqlDbType.NVarChar,255).Value = name; command.Parameters.Add("@type", SqlDbType.VarChar,100).Value = type; command.Parameters.Add("@alt", SqlDbType.NVarChar,500).Value = alt; command.Parameters.Add("@content", SqlDbType.VarBinary,-1).Value = bytes;
    await command.ExecuteNonQueryAsync(ct); return Results.Ok(new { id });
}).RequireAuthorization(policy => policy.RequireRole("Admin"));
app.MapGet("/api/admin/media", async (IConfiguration config, CancellationToken ct) =>
{
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
    await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
    await using var command = new SqlCommand("SELECT id,original_name,mime_type,alt_text,status,created_at FROM dbo.media_assets ORDER BY created_at DESC", db);
    await using var reader = await command.ExecuteReaderAsync(ct); var items = new List<object>();
    while (await reader.ReadAsync(ct)) items.Add(new { id = reader.GetGuid(0), name = reader.GetString(1), mimeType = reader.GetString(2), altText = reader.IsDBNull(3) ? null : reader.GetString(3), status = reader.GetString(4), createdAt = reader.GetDateTime(5) });
    return Results.Ok(items);
}).RequireAuthorization(policy => policy.RequireRole("Admin"));
app.MapPut("/api/admin/media/{id:guid}/status", async (Guid id, MediaStatusRequest item, HttpContext context, IConfiguration config, Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery, CancellationToken ct) =>
{
    try { await antiforgery.ValidateRequestAsync(context); } catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException) { return Results.BadRequest(); }
    if (item.Status is not ("draft" or "published" or "archived")) return Results.BadRequest();
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
    await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
    await using var command = new SqlCommand("UPDATE dbo.media_assets SET status=@status WHERE id=@id", db);
    command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id; command.Parameters.Add("@status", SqlDbType.VarChar, 16).Value = item.Status;
    return await command.ExecuteNonQueryAsync(ct) == 1 ? Results.NoContent() : Results.NotFound();
}).RequireAuthorization(policy => policy.RequireRole("Admin"));
app.MapAdminContentEndpoints();
app.MapManagedContent();

// Only predefined SQL statements are exposed; caller input is never used as SQL identifiers.
var queries = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    ["contact"] = "SELECT heading,description,CASE WHEN email_visible=1 THEN email END AS email,CASE WHEN phone_visible=1 THEN phone END AS phone,CASE WHEN whatsapp_visible=1 THEN whatsapp END AS whatsapp,CASE WHEN location_visible=1 THEN location END AS location,availability FROM dbo.contact_settings",
    ["social"] = "SELECT id,platform,label,url,username,icon,show_footer FROM dbo.social_links WHERE status='published' ORDER BY display_order,label",
    ["skills"] = "SELECT s.id,s.name,s.description,s.is_learning,c.name AS category FROM dbo.skills s LEFT JOIN dbo.skill_categories c ON c.id=s.category_id WHERE s.status='published' AND (s.category_id IS NULL OR c.status='published') ORDER BY c.display_order,s.display_order,s.name",
    ["achievements"] = "SELECT a.id,a.title,a.description,a.issuer,a.kind,a.earned_date,a.expiration_date,a.credential_id,a.verification_url,a.detail,a.outcomes,a.associated_skills,a.featured,CASE WHEN pdf.status='published' THEN a.pdf_id END AS pdf_id,CASE WHEN m.status='published' AND m.mime_type IN ('image/jpeg','image/png','image/webp') THEN a.media_id ELSE NULL END AS media_id,m.alt_text AS media_alt FROM dbo.achievements a LEFT JOIN dbo.media_assets pdf ON pdf.id=a.pdf_id LEFT JOIN dbo.media_assets m ON m.id=a.media_id WHERE a.status='published' ORDER BY a.display_order",
    ["experiences"] = "SELECT id,title,organisation,description FROM dbo.experiences WHERE status='published' ORDER BY display_order",
    ["education"] = "SELECT id,qualification,institution,description FROM dbo.education WHERE status='published' ORDER BY display_order",
    ["services"] = "SELECT s.id,s.title,s.description,CASE WHEN m.status='published' THEN s.media_id END AS media_id,CASE WHEN m.status='published' THEN m.alt_text END AS media_alt FROM dbo.services s LEFT JOIN dbo.media_assets m ON m.id=s.media_id WHERE s.status='published' ORDER BY s.display_order",
    ["profile"] = "SELECT p.full_name,p.brand_name,p.headline,p.tagline,p.bio,p.availability,CASE WHEN p.portrait_visible=1 AND m.status='published' AND m.mime_type IN ('image/jpeg','image/png','image/webp') THEN p.portrait_media_id ELSE NULL END AS portrait_media_id,p.portrait_alt,p.portrait_visible,p.portrait_position_x,p.portrait_position_y,p.portrait_layout FROM dbo.public_profile p LEFT JOIN dbo.media_assets m ON m.id=p.portrait_media_id WHERE p.status='published'",
    ["sections"] = "SELECT section_key,title,description,display_order FROM dbo.site_sections WHERE enabled=1 ORDER BY display_order",
    ["projects"] = "SELECT CASE WHEN cover.status='published' THEN p.cover_id END AS cover_id,CASE WHEN cover.status='published' THEN cover.alt_text END AS cover_alt,p.id,title,slug,short_description,overview,problem_statement,solution,contributions,architecture,challenges,lessons_learned,project_type,project_state,repository_url,live_demo_url,seo_title,seo_description,p.status,featured,display_order FROM dbo.projects p LEFT JOIN dbo.media_assets cover ON cover.id=p.cover_id WHERE p.status='published' AND deleted_at IS NULL ORDER BY display_order",
    ["project-features"] = "SELECT f.project_id,f.content FROM dbo.project_features f JOIN dbo.projects p ON p.id=f.project_id WHERE p.status='published' AND p.deleted_at IS NULL ORDER BY f.display_order",
    ["project-technologies"] = "SELECT t.project_id,t.name FROM dbo.project_technologies t JOIN dbo.projects p ON p.id=t.project_id WHERE p.status='published' AND p.deleted_at IS NULL ORDER BY t.name",
    ["project-media"] = "SELECT pm.project_id,pm.media_id,m.alt_text FROM dbo.project_media pm JOIN dbo.projects p ON p.id=pm.project_id JOIN dbo.media_assets m ON m.id=pm.media_id WHERE p.status='published' AND p.deleted_at IS NULL AND m.status='published' AND m.mime_type IN ('image/jpeg','image/png','image/webp') AND LEN(LTRIM(RTRIM(COALESCE(m.alt_text,''))))>0 ORDER BY pm.display_order,pm.media_id",
};
app.MapGet("/api/content/{section}", async (string section, IConfiguration config, CancellationToken cancellationToken) =>
{
    if (!queries.TryGetValue(section, out var sql)) return Results.NotFound();
    var connectionString = config.GetConnectionString("Portfolio");
    if (string.IsNullOrWhiteSpace(connectionString)) return Results.Problem("Content is temporarily unavailable.", statusCode: 503);
    await using var connection = new SqlConnection(connectionString);
    await connection.OpenAsync(cancellationToken);
    await using var command = new SqlCommand(sql, connection);
    await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, cancellationToken);
    var rows = new List<Dictionary<string, object?>>();
    while (await reader.ReadAsync(cancellationToken))
    {
        var row = new Dictionary<string, object?>();
        for (var i = 0; i < reader.FieldCount; i++) row[reader.GetName(i)] = await reader.IsDBNullAsync(i, cancellationToken) ? null : reader.GetValue(i);
        rows.Add(row);
    }
    return Results.Json(rows, new JsonSerializerOptions(JsonSerializerDefaults.Web));
});
app.MapGet("/api/resume/availability", async (IConfiguration config, CancellationToken ct) =>
{
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
    await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
    await using var command = new SqlCommand("SELECT COUNT(*) FROM dbo.public_profile p JOIN dbo.media_assets m ON m.id=p.resume_media_id WHERE p.id=1 AND p.status='published' AND m.status='published' AND m.mime_type='application/pdf'", db);
    return Results.Ok(new { available = Convert.ToInt32(await command.ExecuteScalarAsync(ct)) == 1 });
});
app.MapGet("/api/resume/download", async (HttpContext context, IConfiguration config, CancellationToken ct) =>
{
    var cs = config.GetConnectionString("Portfolio"); if (string.IsNullOrWhiteSpace(cs)) return Results.StatusCode(503);
    await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
    await using var command = new SqlCommand("SELECT m.content FROM dbo.public_profile p JOIN dbo.media_assets m ON m.id=p.resume_media_id WHERE p.id=1 AND p.status='published' AND m.status='published' AND m.mime_type='application/pdf'", db);
    var content = await command.ExecuteScalarAsync(ct); if (content is not byte[] bytes) return Results.NotFound();
    context.Response.Headers.XContentTypeOptions = "nosniff"; return Results.File(bytes, "application/pdf", "resume.pdf");
});
app.MapGet("/sitemap.xml", async (IConfiguration config, CancellationToken ct) =>
{
    var cs = config.GetConnectionString("Portfolio");
    if (string.IsNullOrWhiteSpace(cs) || !Uri.TryCreate(config["Site:PublicUrl"], UriKind.Absolute, out var site) || site.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(site.UserInfo) || site.AbsolutePath != "/" || !string.IsNullOrEmpty(site.Query) || !string.IsNullOrEmpty(site.Fragment)) return Results.StatusCode(503);
    var origin = site.GetLeftPart(UriPartial.Authority); XNamespace ns = "http://www.sitemaps.org/schemas/sitemap/0.9";
    var entries = new List<XElement>();
    foreach (var path in new[] { "/", "/projects", "/achievements", "/resume" }) entries.Add(new XElement(ns + "url", new XElement(ns + "loc", origin + path)));
    await using var db = new SqlConnection(cs); await db.OpenAsync(ct); await using var command = new SqlCommand("SELECT slug FROM dbo.projects WHERE status='published' AND deleted_at IS NULL ORDER BY display_order,id", db); await using var reader = await command.ExecuteReaderAsync(ct);
    while (await reader.ReadAsync(ct)) entries.Add(new XElement(ns + "url", new XElement(ns + "loc", origin + "/projects/" + Uri.EscapeDataString(reader.GetString(0)))));
    return Results.Text(new XDocument(new XElement(ns + "urlset", entries)).ToString(), "application/xml; charset=utf-8");
});
app.MapGet("/robots.txt", (IConfiguration config) =>
{
    // Do not disallow /admin here: crawlers must fetch its noindex response header.
    var robots = "User-agent: *\nAllow: /\n";
    if (Uri.TryCreate(config["Site:PublicUrl"], UriKind.Absolute, out var site) && site.Scheme == Uri.UriSchemeHttps && string.IsNullOrEmpty(site.UserInfo) && site.AbsolutePath == "/" && string.IsNullOrEmpty(site.Query) && string.IsNullOrEmpty(site.Fragment)) robots += "Sitemap: " + site.GetLeftPart(UriPartial.Authority) + "/sitemap.xml\n";
    return Results.Text(robots, "text/plain; charset=utf-8");
});
static async Task<IResult> ServeAdminShellAsync(HttpContext context, IConfiguration config, CancellationToken ct)
{
    context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    context.Response.Headers.CacheControl = "no-store";
    if (!AdminAccessControl.IsAdminPrincipal(context.User))
        return await PublicSeoPages.NotFoundAsync(context, config, ct);
    var templatePath = config["Frontend:IndexPath"];
    if (string.IsNullOrWhiteSpace(templatePath) || !File.Exists(templatePath)) return Results.StatusCode(503);
    return Results.Content(await File.ReadAllTextAsync(templatePath, ct), "text/html; charset=utf-8");
}
app.MapGet("/admin", ServeAdminShellAsync);
app.MapGet("/admin/{**path}", ServeAdminShellAsync);
app.MapGet("/", (IConfiguration config, CancellationToken ct) => PublicSeoPages.RenderAsync("home", config, ct));
app.MapGet("/projects", (IConfiguration config, CancellationToken ct) => PublicSeoPages.RenderAsync("projects", config, ct));
app.MapGet("/achievements", (IConfiguration config, CancellationToken ct) => PublicSeoPages.RenderAsync("achievements", config, ct));
app.MapGet("/resume", (IConfiguration config, CancellationToken ct) => PublicSeoPages.RenderAsync("resume", config, ct));
app.MapGet("/projects/{slug}", async (string slug, HttpContext context, IConfiguration config, CancellationToken ct) =>
{
    var cs = config.GetConnectionString("Portfolio"); var templatePath = config["Frontend:IndexPath"];
    if (string.IsNullOrWhiteSpace(cs) || string.IsNullOrWhiteSpace(templatePath) || !File.Exists(templatePath) || !Uri.TryCreate(config["Site:PublicUrl"], UriKind.Absolute, out var site) || site.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(site.UserInfo) || site.AbsolutePath != "/" || !string.IsNullOrEmpty(site.Query) || !string.IsNullOrEmpty(site.Fragment)) return Results.StatusCode(503);
    if (slug.Length > 200) return await PublicSeoPages.NotFoundAsync(context, config, ct);
    await using var db = new SqlConnection(cs); await db.OpenAsync(ct);
    await using var command = new SqlCommand("SELECT title,short_description,overview,seo_title,seo_description FROM dbo.projects WHERE slug=@slug AND status='published' AND deleted_at IS NULL", db); command.Parameters.Add("@slug", SqlDbType.VarChar, 200).Value = slug;
    await using var reader = await command.ExecuteReaderAsync(ct); if (!await reader.ReadAsync(ct)) return await PublicSeoPages.NotFoundAsync(context, config, ct);
    var name = reader.GetString(0); var summary = reader.IsDBNull(1) ? "" : reader.GetString(1); var overview = reader.IsDBNull(2) ? "" : reader.GetString(2); var title = reader.IsDBNull(3) || string.IsNullOrWhiteSpace(reader.GetString(3)) ? name + " | ME10X" : reader.GetString(3); var description = reader.IsDBNull(4) || string.IsNullOrWhiteSpace(reader.GetString(4)) ? summary : reader.GetString(4);
    var canonical = site.GetLeftPart(UriPartial.Authority) + "/projects/" + Uri.EscapeDataString(slug); var encode = HtmlEncoder.Default;
    var structured = JsonSerializer.Serialize(new Dictionary<string, string> { ["@context"] = "https://schema.org", ["@type"] = "CreativeWork", ["name"] = name, ["description"] = summary, ["url"] = canonical });
    var head = $"<title>{encode.Encode(title)}</title><meta name=\"description\" content=\"{encode.Encode(description)}\"><link rel=\"canonical\" href=\"{encode.Encode(canonical)}\"><meta property=\"og:title\" content=\"{encode.Encode(title)}\"><meta property=\"og:description\" content=\"{encode.Encode(description)}\"><meta property=\"og:type\" content=\"article\"><meta property=\"og:url\" content=\"{encode.Encode(canonical)}\"><meta name=\"twitter:card\" content=\"summary\"><meta name=\"twitter:title\" content=\"{encode.Encode(title)}\"><meta name=\"twitter:description\" content=\"{encode.Encode(description)}\"><script id=\"page-structured-data\" type=\"application/ld+json\">{structured}</script>";
    var template = await File.ReadAllTextAsync(templatePath, ct); const string start = "<!--seo-head-start-->"; const string end = "<!--seo-head-end-->"; var first = template.IndexOf(start, StringComparison.Ordinal); var last = template.IndexOf(end, StringComparison.Ordinal);
    if (first < 0 || last < first || !template.Contains("<!--seo-content-->", StringComparison.Ordinal)) return Results.StatusCode(503);
    var html = template[..first] + head + template[(last + end.Length)..]; html = html.Replace("<!--seo-content-->", $"<main><h1>{encode.Encode(name)}</h1><p>{encode.Encode(summary)}</p><p>{encode.Encode(overview)}</p></main>", StringComparison.Ordinal);
    return Results.Content(html, "text/html; charset=utf-8");
});
app.MapGet("/api/social/icon", async (string? platform, string? url, HttpContext context, IHttpClientFactory clients, CancellationToken ct) =>
{
    var icon = await SocialIcons.FetchOrGetAsync(platform, url, clients, ct);
    if (icon is null) return Results.NotFound();
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.ContentSecurityPolicy = "sandbox";
    context.Response.Headers.CacheControl = "public, max-age=86400";
    return Results.Bytes(icon.Bytes, icon.ContentType);
});
app.MapGet("/api/media/{id:guid}", async (Guid id, HttpContext context, IConfiguration config, CancellationToken ct) =>
{
    var connectionString = config.GetConnectionString("Portfolio");
    if (string.IsNullOrWhiteSpace(connectionString)) return Results.StatusCode(503);
    await using var connection = new SqlConnection(connectionString); await connection.OpenAsync(ct);
    await using var command = new SqlCommand("SELECT mime_type,content FROM dbo.media_assets WHERE id=@id AND status='published'", connection);
    command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
    await using var reader = await command.ExecuteReaderAsync(ct);
    if (!await reader.ReadAsync(ct)) return Results.NotFound();
    context.Response.Headers.XContentTypeOptions = "nosniff";
    var mime = reader.GetString(0);
    return Results.File((byte[])reader["content"], mime, fileDownloadName: mime == "application/pdf" ? "document.pdf" : null, enableRangeProcessing: false);
});
app.MapGet("/api/contact/challenge", async (HttpContext context,IConfiguration config,CancellationToken ct) => {
    var local=app.Environment.IsDevelopment() && context.Connection.RemoteIpAddress is {} ip && System.Net.IPAddress.IsLoopback(ip);
    if(!local)return Results.Ok(new {local=false});
    await using var db=new SqlConnection(config.GetConnectionString("Portfolio"));await db.OpenAsync(ct);
    var id=Guid.NewGuid();await using var cmd=new SqlCommand("DELETE dbo.contact_challenges WHERE created_at<DATEADD(minute,-15,SYSUTCDATETIME()); INSERT dbo.contact_challenges(id) VALUES(@id)",db);cmd.Parameters.AddWithValue("@id",id);await cmd.ExecuteNonQueryAsync(ct);
    context.Response.Headers.CacheControl="no-store";return Results.Ok(new {local=true,token=id.ToString()});
}).RequireRateLimiting("contact-challenge");
app.MapPost("/api/contact", async (ContactRequest request, HttpContext context, IConfiguration config, IHttpClientFactory clients, CancellationToken ct) =>
{
    if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 120 || string.IsNullOrWhiteSpace(request.Email) || request.Email.Length > 254 || !new EmailAddressAttribute().IsValid(request.Email) || string.IsNullOrWhiteSpace(request.Description) || request.Description.Trim().Length < 10 || request.Description.Length > 5000 || request.Service?.Length > 200 || request.Budget?.Length > 100 || string.IsNullOrWhiteSpace(request.Token) || request.Token.Length > 2048) return Results.BadRequest();
    if(!string.IsNullOrEmpty(request.Website))return Results.BadRequest();
    var connectionString=config.GetConnectionString("Portfolio");if(string.IsNullOrWhiteSpace(connectionString))return Results.StatusCode(503);
    var local=app.Environment.IsDevelopment() && context.Connection.RemoteIpAddress is {} ip && System.Net.IPAddress.IsLoopback(ip);
    if(!local) {
    var secret = config["Turnstile:Secret"]; var expectedHost = config["Turnstile:Hostname"];
    if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(expectedHost) || string.IsNullOrWhiteSpace(connectionString)) return Results.StatusCode(503);
    using var response = await clients.CreateClient().PostAsync("https://challenges.cloudflare.com/turnstile/v0/siteverify", new FormUrlEncodedContent(new Dictionary<string, string> { ["secret"] = secret, ["response"] = request.Token }), ct);
    if (!response.IsSuccessStatusCode) return Results.BadRequest();
    using var verification = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(ct));
    if (!verification.RootElement.TryGetProperty("success", out var success) || !success.GetBoolean() || !verification.RootElement.TryGetProperty("hostname", out var hostname) || !string.Equals(hostname.GetString(), expectedHost, StringComparison.OrdinalIgnoreCase)) return Results.BadRequest();
    }
    await using var connection = new SqlConnection(connectionString); await connection.OpenAsync(ct);
    await using var transaction=(SqlTransaction)await connection.BeginTransactionAsync(ct);
    if(local) {
        if(!Guid.TryParse(request.Token,out var challenge))return Results.BadRequest();
        await using var consume=new SqlCommand("DELETE dbo.contact_challenges WHERE id=@id AND created_at<=DATEADD(second,-2,SYSUTCDATETIME()) AND created_at>=DATEADD(minute,-15,SYSUTCDATETIME())",connection,transaction);consume.Parameters.AddWithValue("@id",challenge);
        if(await consume.ExecuteNonQueryAsync(ct)!=1)return Results.BadRequest();
    }
    await using var command = new SqlCommand("INSERT INTO dbo.contact_messages (name,email,service,description,budget,deadline) VALUES (@name,@email,@service,@description,@budget,@deadline)", connection,transaction);
    command.Parameters.Add("@name", SqlDbType.NVarChar, 120).Value = request.Name.Trim(); command.Parameters.Add("@email", SqlDbType.NVarChar, 254).Value = request.Email.Trim(); command.Parameters.Add("@service", SqlDbType.NVarChar, 200).Value = (object?)request.Service ?? DBNull.Value; command.Parameters.Add("@description", SqlDbType.NVarChar, -1).Value = request.Description.Trim(); command.Parameters.Add("@budget", SqlDbType.NVarChar, 100).Value = (object?)request.Budget ?? DBNull.Value; command.Parameters.Add("@deadline", SqlDbType.Date).Value = (object?)request.Deadline ?? DBNull.Value;
    await command.ExecuteNonQueryAsync(ct); await transaction.CommitAsync(ct); return Results.NoContent();
}).RequireRateLimiting("contact");
app.MapFallback(async (HttpContext context, IConfiguration config, CancellationToken ct) =>
{
    if (context.Request.Path.StartsWithSegments("/api") || context.Request.Path.StartsWithSegments("/assets")) return Results.NotFound();
    return await PublicSeoPages.NotFoundAsync(context, config, ct);
});
app.Run();
record ContactRequest(string Name, string Email, string Description, string Token, string? Service, string? Budget, DateOnly? Deadline, string? Website = null);
record LoginRequest(string Email, string Password);
record SkillRequest(string Name, string? Description, bool IsLearning, string Status, int DisplayOrder);
record MediaStatusRequest(string Status);
record PortraitRequest(Guid? MediaId, string? Alt, bool Visible, int PositionX, int PositionY, string Layout);
record ResumeRequest(Guid? MediaId);
record GalleryRequest(int DisplayOrder);
record ProjectSeoRequest(string? Title, string? Description);
