using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;

// Isolated LocalDB only. Generated credentials and keys are test-only and never printed.
await using var fixture = args.Contains("--integrations") ? await IntegrationFixture.Create() : null;
var cs = fixture?.Connection ?? (args.Contains("--portrait") ? @"Server=(localdb)\ME10XPortfolioTest;Database=ME10XPortraitCmsTest;Integrated Security=true;TrustServerCertificate=true" : @"Server=(localdb)\ME10XPortfolioTest;Database=ME10XPortfolioTest;Integrated Security=true;TrustServerCertificate=true");
var id = Guid.NewGuid(); var email = $"{id}@example.invalid"; var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
var temporary = Path.Combine(Path.GetTempPath(), "me10x-auth-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temporary);
var keys = Directory.CreateDirectory(Path.Combine(temporary, "keys"));
var hash = new PasswordHasher<string>().HashPassword(id.ToString(), password);
var certRequest = new CertificateRequest("CN=localhost", RSA.Create(2048), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
var san = new SubjectAlternativeNameBuilder(); san.AddDnsName("localhost"); certRequest.CertificateExtensions.Add(san.Build());
using var cert = certRequest.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
var certPassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)); var certPath = Path.Combine(temporary, "test.pfx"); await File.WriteAllBytesAsync(certPath, cert.Export(X509ContentType.Pfx, certPassword));
using var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start(); var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
await using var db = new SqlConnection(cs); await db.OpenAsync();
await using (var seed = new SqlCommand("INSERT dbo.admin_users(id,email,password_hash,enabled) VALUES (@id,@email,@hash,1)", db))
{
    seed.Parameters.AddWithValue("@id", id);
    seed.Parameters.AddWithValue("@email", email);
    seed.Parameters.AddWithValue("@hash", hash);
    await seed.ExecuteNonQueryAsync();
}
Guid? mediaId = null; Guid? pdfId = null; Guid? projectId = null; Process? process = null;
try
{
    var api = Path.GetFullPath(Path.Combine("server", "Portfolio.Api", "bin", "Debug", "net10.0", "Portfolio.Api.dll"));
    var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
    start.ArgumentList.Add(api); start.Environment["ASPNETCORE_ENVIRONMENT"] = "Testing"; start.Environment["ExperimentalAdminLogin"] = "true"; start.Environment["ConnectionStrings__Portfolio"] = cs; start.Environment["AuthTestKeyDirectory"] = keys.FullName; start.Environment["Site__PublicUrl"] = "https://portfolio.example.invalid/"; start.Environment["Frontend__IndexPath"] = Path.GetFullPath(Path.Combine("dist", "index.html")); start.Environment["Frontend__DistDirectory"] = Path.GetFullPath("dist"); start.Environment["ASPNETCORE_URLS"] = $"https://127.0.0.1:{port}"; start.Environment["ASPNETCORE_Kestrel__Certificates__Default__Path"] = certPath; start.Environment["ASPNETCORE_Kestrel__Certificates__Default__Password"] = certPassword;
    start.Environment["Email__Enabled"]="false";
    start.Environment["GitHub__Token"]="";
    start.Environment["Database__Provider"]="SqlServer";
    start.Environment["Turnstile__Secret"]="";
    if (fixture!=null)
    {
        start.Environment["ASPNETCORE_ENVIRONMENT"]="Development";
        start.Environment["Email__ProcessQueue"]="false"; // Only the test's fake HTTP handler drains this database.
        start.Environment["Email__Enabled"]="true";
        start.Environment["Email__ApiKey"]="mock";
        start.Environment["Email__OwnerAddress"]="owner@example.invalid";
        start.Environment["Email__SenderAddress"]="me@example.invalid";
    }
    process = Process.Start(start) ?? throw new Exception("Unable to start test API"); process.OutputDataReceived += (_, _) => { }; process.ErrorDataReceived += (_, _) => { }; process.BeginOutputReadLine(); process.BeginErrorReadLine();
    using var handler = new HttpClientHandler { CookieContainer = new CookieContainer(), ServerCertificateCustomValidationCallback = (_, _, _, _) => true };
    using var client = new HttpClient(handler) { BaseAddress = new Uri($"https://localhost:{port}"), Timeout = TimeSpan.FromSeconds(5) };
    for (var attempt = 0; ; attempt++) { try { using var ready = await client.GetAsync("/api/auth/csrf"); if (ready.IsSuccessStatusCode) break; } catch (HttpRequestException) { } if (attempt >= 40 || process.HasExited) throw new Exception("Test API did not start"); await Task.Delay(250); }
    using (var anonymous = await client.GetAsync("/api/admin/skills")) if (anonymous.StatusCode != HttpStatusCode.Unauthorized) throw new Exception("Anonymous CMS access was not denied");
    if (fixture!=null)
    {
        if (!args.Contains("--lockout")) await fixture.Verify(client,db);
    }
    if (args.Contains("--portrait")) { using var anonymous = await client.GetAsync("/api/admin/profile/portrait"); if (anonymous.StatusCode != HttpStatusCode.Unauthorized) throw new Exception("Anonymous portrait settings access was not denied"); }
    using (var registration = await client.PostAsJsonAsync("/api/auth/register", new { email, password })) if (registration.StatusCode != HttpStatusCode.NotFound) throw new Exception("Public registration was unexpectedly exposed");
    async Task<string> Csrf() { using var response = await client.GetAsync("/api/auth/csrf"); response.EnsureSuccessStatusCode(); using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); return json.RootElement.GetProperty("token").GetString()!; }
    if (args.Contains("--lockout"))
    {
        for (var attempt = 0; attempt < 5; attempt++) { using var failure = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login") { Content = JsonContent.Create(new { email, password = password + "wrong" }) }; failure.Headers.Add("X-CSRF-TOKEN", await Csrf()); using var response = await client.SendAsync(failure); if (response.StatusCode != HttpStatusCode.Unauthorized) throw new Exception($"Unexpected failed-login status {(int)response.StatusCode}"); }
        await using var checkLock = new SqlCommand("SELECT COUNT(*) FROM dbo.admin_users WHERE id=@id AND failed_attempts=5 AND locked_until>SYSUTCDATETIME()", db); checkLock.Parameters.AddWithValue("@id", id); if (Convert.ToInt32(await checkLock.ExecuteScalarAsync()) != 1) throw new Exception("Account lockout was not persisted");
        using var limited = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login") { Content = JsonContent.Create(new { email, password }) }; limited.Headers.Add("X-CSRF-TOKEN", await Csrf()); using var limitedResponse = await client.SendAsync(limited); if (limitedResponse.StatusCode != HttpStatusCode.TooManyRequests) throw new Exception("Login rate limit was not enforced");
        Console.WriteLine("Five failed logins persisted account lockout and triggered the test API rate limit."); return;
    }
    using (var noCsrfLogin = await client.PostAsJsonAsync("/api/auth/login", new { email, password })) if (noCsrfLogin.StatusCode != HttpStatusCode.BadRequest) throw new Exception("Login without CSRF was not rejected");
    using (var login = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login") { Content = JsonContent.Create(new { email, password }) }) { login.Headers.Add("X-CSRF-TOKEN", await Csrf()); using var response = await client.SendAsync(login); if (response.StatusCode != HttpStatusCode.NoContent) throw new Exception($"Login returned {(int)response.StatusCode}"); }
    using (var session = await client.GetAsync("/api/auth/session")) if (!session.IsSuccessStatusCode) throw new Exception("Authenticated session failed");
    if (fixture!=null)
    {
        const string endpoint="/api/admin/manage/integrations";
        (await client.GetAsync(endpoint)).EnsureSuccessStatusCode();
        (await client.GetAsync("/api/admin/manage/enquiries")).EnsureSuccessStatusCode();
        if ((await client.PostAsync(endpoint+"/sync",null)).StatusCode!=HttpStatusCode.BadRequest)
            throw new Exception("Missing CSRF accepted");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN",await Csrf());
        await IntegrationFixture.CheckEducation(client);
        var enquiryId=(Guid)(await new SqlCommand("SELECT id FROM dbo.contact_messages",db).ExecuteScalarAsync())!;
        await new SqlCommand("UPDATE dbo.enquiry_mail SET state='Failed' WHERE kind='owner'",db).ExecuteNonQueryAsync();
        var retry=endpoint+"/retry/"+enquiryId+"/owner";
        (await client.PostAsync(retry,null)).EnsureSuccessStatusCode();
        if((await client.PostAsync(retry,null)).StatusCode!=HttpStatusCode.Conflict)
            throw new Exception("Duplicate retry accepted");
        var options=new {username="new-user",heading="History",summary="",display_order=25,visible=true,visitor=false,owner_mail=true};
        (await client.PostAsJsonAsync(endpoint,options)).EnsureSuccessStatusCode();
        var switched=await client.GetFromJsonAsync<JsonElement>("/api/github/activity");
        if(!switched.GetProperty("waiting").GetBoolean())throw new Exception("Mixed GitHub accounts");
        if((await client.PostAsync(endpoint+"/sync",null)).StatusCode!=HttpStatusCode.ServiceUnavailable)
            throw new Exception("Missing token not handled");
        Console.WriteLine("CMS authentication, CSRF, enquiries, settings and account isolation passed.");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
    }
    using (var withoutCsrf = await client.PostAsJsonAsync("/api/admin/skills", new { name = "test", description = (string?)null, isLearning = false, status = "draft", displayOrder = 0 })) if (withoutCsrf.StatusCode != HttpStatusCode.BadRequest) throw new Exception("CMS write without CSRF was not rejected");
    var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
    using (var form = new MultipartFormDataContent()) { form.Add(new ByteArrayContent(png), "file", "test.png"); form.Add(new StringContent("Integration test"), "altText"); using var upload = new HttpRequestMessage(HttpMethod.Post, "/api/admin/media") { Content = form }; upload.Headers.Add("X-CSRF-TOKEN", await Csrf()); using var response = await client.SendAsync(upload); if (!response.IsSuccessStatusCode) throw new Exception($"Upload returned {(int)response.StatusCode}"); using var result = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); mediaId = result.RootElement.GetProperty("id").GetGuid(); }
    await using (var check = new SqlCommand("SELECT COUNT(*) FROM dbo.media_assets WHERE id=@id AND status='draft'", db)) { check.Parameters.AddWithValue("@id", mediaId.Value); if (Convert.ToInt32(await check.ExecuteScalarAsync()) != 1) throw new Exception("Draft upload missing"); }
    using (var handler2 = new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, _, _, _) => true }) using (var anonymous = new HttpClient(handler2) { BaseAddress = client.BaseAddress }) using (var response = await anonymous.GetAsync($"/api/media/{mediaId}")) if (response.StatusCode != HttpStatusCode.NotFound) throw new Exception("Draft media was publicly readable");
    if (args.Contains("--portrait"))
    {
        var portrait = new { mediaId, alt = "Test portrait", visible = true, positionX = 23, positionY = 67, layout = "framed" };
        using (var noCsrf = await client.PutAsJsonAsync("/api/admin/profile/portrait", portrait)) if (noCsrf.StatusCode != HttpStatusCode.BadRequest) throw new Exception("Portrait write without CSRF was not rejected");
        async Task<HttpStatusCode> Put(string path, object body) { using var request = new HttpRequestMessage(HttpMethod.Put, path) { Content = JsonContent.Create(body) }; request.Headers.Add("X-CSRF-TOKEN", await Csrf()); using var response = await client.SendAsync(request); return response.StatusCode; }
        if (await Put("/api/admin/profile/portrait", portrait) != HttpStatusCode.BadRequest) throw new Exception("Draft image was accepted as portrait");
        if (await Put($"/api/admin/media/{mediaId}/status", new { status = "published" }) != HttpStatusCode.NoContent) throw new Exception("Media publication failed");
        projectId = Guid.NewGuid(); var slug = "integration-" + projectId.Value.ToString("N");
        await using (var project = new SqlCommand("INSERT dbo.projects(id,title,slug,short_description,seo_title,seo_description,status) VALUES (@id,'Integration <unsafe> project',@slug,'Test description','SEO <unsafe> title','Test SEO description','published')", db)) { project.Parameters.AddWithValue("@id", projectId.Value); project.Parameters.AddWithValue("@slug", slug); await project.ExecuteNonQueryAsync(); }
        using (var home = await client.GetAsync("/")) { home.EnsureSuccessStatusCode(); var html = await home.Content.ReadAsStringAsync(); if (!html.Contains("Isolated CMS fixture", StringComparison.Ordinal) || !html.Contains("application/ld+json", StringComparison.Ordinal)) throw new Exception("Server-rendered home metadata missing"); }
        using (var robots = await client.GetAsync("/robots.txt")) { robots.EnsureSuccessStatusCode(); var text = await robots.Content.ReadAsStringAsync(); if (text.Contains("Disallow: /admin", StringComparison.Ordinal) || !text.Contains("https://portfolio.example.invalid/sitemap.xml", StringComparison.Ordinal)) throw new Exception("Crawler directives missing or admin noindex blocked"); }
        foreach (var adminPath in new[] { "/admin", "/admin/login" }) using (var adminPage = await client.GetAsync(adminPath)) { adminPage.EnsureSuccessStatusCode(); if (!adminPage.Headers.TryGetValues("X-Robots-Tag", out var values) || !values.Contains("noindex, nofollow")) throw new Exception("Administrator noindex header missing"); }
        using (var missing = await client.GetAsync("/missing-page")) { if (missing.StatusCode != HttpStatusCode.NotFound || !(await missing.Content.ReadAsStringAsync()).Contains("Page not found", StringComparison.Ordinal)) throw new Exception("Direct 404 fallback failed"); }
        var asset = Directory.GetFiles(Path.Combine("dist", "assets"), "*.css").Select(Path.GetFileName).First(); using (var response = await client.GetAsync("/assets/" + asset)) if (!response.IsSuccessStatusCode) throw new Exception("Built frontend assets were not served");
        using (var listing = await client.GetAsync("/projects")) { listing.EnsureSuccessStatusCode(); var html = await listing.Content.ReadAsStringAsync(); if (!html.Contains("Integration &lt;unsafe&gt; project", StringComparison.Ordinal) || html.Contains("<unsafe>", StringComparison.Ordinal)) throw new Exception("Server-rendered project listing missing or unsafe"); }
        using (var achievements = await client.GetAsync("/achievements")) achievements.EnsureSuccessStatusCode();
        using (var resumePage = await client.GetAsync("/resume")) { resumePage.EnsureSuccessStatusCode(); if ((await resumePage.Content.ReadAsStringAsync()).Contains("href=\"/api/resume/download\"", StringComparison.Ordinal)) throw new Exception("Unavailable résumé link was rendered"); }
        if (await Put($"/api/admin/projects/{projectId}/media/{mediaId}", new { displayOrder = 1 }) != HttpStatusCode.NoContent) throw new Exception("Gallery association failed");
        using (var gallery = await client.GetAsync("/api/content/project-media")) { gallery.EnsureSuccessStatusCode(); using var json = JsonDocument.Parse(await gallery.Content.ReadAsStringAsync()); if (!json.RootElement.EnumerateArray().Any(row => row.GetProperty("project_id").GetGuid() == projectId && row.GetProperty("media_id").GetGuid() == mediaId)) throw new Exception("Published gallery association missing"); }
        using (var sitemap = await client.GetAsync("/sitemap.xml")) { sitemap.EnsureSuccessStatusCode(); if (!(await sitemap.Content.ReadAsStringAsync()).Contains("https://portfolio.example.invalid/projects/" + slug, StringComparison.Ordinal)) throw new Exception("Published project missing from sitemap"); }
        using (var rendered = await client.GetAsync("/projects/" + slug)) { rendered.EnsureSuccessStatusCode(); var html = await rendered.Content.ReadAsStringAsync(); if (!html.Contains("SEO &lt;unsafe&gt; title", StringComparison.Ordinal) || !html.Contains("Integration &lt;unsafe&gt; project", StringComparison.Ordinal) || html.Contains("<unsafe>", StringComparison.Ordinal) || !html.Contains("https://portfolio.example.invalid/projects/" + slug, StringComparison.Ordinal)) throw new Exception("Server-rendered SEO content was missing or not escaped"); }
        using (var noCsrfSeo = await client.PutAsJsonAsync($"/api/admin/projects/{projectId}/seo", new { title = "Changed title", description = "Changed description" })) if (noCsrfSeo.StatusCode != HttpStatusCode.BadRequest) throw new Exception("SEO write without CSRF was not rejected");
        if (await Put($"/api/admin/projects/{projectId}/seo", new { title = "Updated SEO title", description = "Updated SEO description" }) != HttpStatusCode.NoContent) throw new Exception("SEO update failed");
        using (var rendered = await client.GetAsync("/projects/" + slug)) { var html = await rendered.Content.ReadAsStringAsync(); if (!html.Contains("Updated SEO title", StringComparison.Ordinal) || !html.Contains("Updated SEO description", StringComparison.Ordinal)) throw new Exception("Updated metadata was not rendered"); }
        await using (var draft = new SqlCommand("UPDATE dbo.projects SET status='draft' WHERE id=@id", db)) { draft.Parameters.AddWithValue("@id", projectId.Value); await draft.ExecuteNonQueryAsync(); }
        using (var gallery = await client.GetAsync("/api/content/project-media")) { using var json = JsonDocument.Parse(await gallery.Content.ReadAsStringAsync()); if (json.RootElement.EnumerateArray().Any(row => row.GetProperty("project_id").GetGuid() == projectId)) throw new Exception("Draft project gallery was exposed"); }
        using (var sitemap = await client.GetAsync("/sitemap.xml")) if ((await sitemap.Content.ReadAsStringAsync()).Contains(slug, StringComparison.Ordinal)) throw new Exception("Draft project appeared in sitemap");
        using (var rendered = await client.GetAsync("/projects/" + slug)) if (rendered.StatusCode != HttpStatusCode.NotFound) throw new Exception("Draft project was server-rendered");
        using (var remove = new HttpRequestMessage(HttpMethod.Delete, $"/api/admin/projects/{projectId}/media/{mediaId}")) { remove.Headers.Add("X-CSRF-TOKEN", await Csrf()); using var response = await client.SendAsync(remove); if (response.StatusCode != HttpStatusCode.NoContent) throw new Exception("Gallery removal failed"); }
        var pdfBytes = Encoding.ASCII.GetBytes("%PDF-1.4\n% integration fixture\n%%EOF");
        using (var form = new MultipartFormDataContent()) { form.Add(new ByteArrayContent(pdfBytes), "file", "test.pdf"); using var upload = new HttpRequestMessage(HttpMethod.Post, "/api/admin/media") { Content = form }; upload.Headers.Add("X-CSRF-TOKEN", await Csrf()); using var response = await client.SendAsync(upload); response.EnsureSuccessStatusCode(); using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()); pdfId = json.RootElement.GetProperty("id").GetGuid(); }
        if (await Put("/api/admin/profile/resume", new { mediaId = pdfId }) != HttpStatusCode.BadRequest) throw new Exception("Draft résumé was accepted");
        if (await Put($"/api/admin/media/{pdfId}/status", new { status = "published" }) != HttpStatusCode.NoContent || await Put("/api/admin/profile/resume", new { mediaId = pdfId }) != HttpStatusCode.NoContent) throw new Exception("Published résumé selection failed");
        using (var resumePage = await client.GetAsync("/resume")) if (!(await resumePage.Content.ReadAsStringAsync()).Contains("href=\"/api/resume/download\"", StringComparison.Ordinal)) throw new Exception("Available résumé link missing from server-rendered page");
        using (var resume = await client.GetAsync("/api/resume/download")) { resume.EnsureSuccessStatusCode(); if (!(await resume.Content.ReadAsByteArrayAsync()).SequenceEqual(pdfBytes) || resume.Content.Headers.ContentDisposition?.DispositionType != "attachment") throw new Exception("Résumé download mismatch"); }
        if (await Put($"/api/admin/media/{pdfId}/status", new { status = "draft" }) != HttpStatusCode.NoContent) throw new Exception("Résumé unpublication failed");
        using (var resume = await client.GetAsync("/api/resume/download")) if (resume.StatusCode != HttpStatusCode.NotFound) throw new Exception("Unpublished résumé was downloadable");
        if (await Put("/api/admin/profile/resume", new { mediaId = (Guid?)null }) != HttpStatusCode.NoContent) throw new Exception("Résumé removal failed");
        if (await Put("/api/admin/profile/portrait", new { mediaId, alt = "", visible = true, positionX = 23, positionY = 67, layout = "framed" }) != HttpStatusCode.BadRequest) throw new Exception("Empty portrait alt was accepted");
        if (await Put("/api/admin/profile/portrait", new { mediaId, alt = "Test portrait", visible = true, positionX = 101, positionY = 67, layout = "framed" }) != HttpStatusCode.BadRequest) throw new Exception("Invalid portrait position was accepted");
        if (await Put("/api/admin/profile/portrait", new { mediaId, alt = "Test portrait", visible = true, positionX = 23, positionY = 67, layout = "unsupported" }) != HttpStatusCode.BadRequest) throw new Exception("Unsupported portrait layout was accepted");
        if (await Put("/api/admin/profile/portrait", portrait) != HttpStatusCode.NoContent) throw new Exception("Portrait selection failed");
        using (var profile = await client.GetAsync("/api/content/profile")) { profile.EnsureSuccessStatusCode(); using var json = JsonDocument.Parse(await profile.Content.ReadAsStringAsync()); var entry = json.RootElement[0]; if (entry.GetProperty("portrait_media_id").GetGuid() != mediaId || entry.GetProperty("portrait_position_x").GetInt32() != 23 || entry.GetProperty("portrait_position_y").GetInt32() != 67 || entry.GetProperty("portrait_layout").GetString() != "framed") throw new Exception("Public portrait settings do not match"); }
        if (await Put("/api/admin/profile/portrait", new { mediaId, alt = "Test portrait", visible = false, positionX = 23, positionY = 67, layout = "framed" }) != HttpStatusCode.NoContent) throw new Exception("Hiding portrait failed");
        using (var profile = await client.GetAsync("/api/content/profile")) { using var json = JsonDocument.Parse(await profile.Content.ReadAsStringAsync()); if (json.RootElement[0].GetProperty("portrait_media_id").ValueKind != JsonValueKind.Null) throw new Exception("Hidden portrait reference leaked through public profile"); }
        if (await Put("/api/admin/profile/portrait", new { mediaId = (Guid?)null, alt = (string?)null, visible = true, positionX = 50, positionY = 40, layout = "editorial" }) != HttpStatusCode.NoContent) throw new Exception("Portrait removal failed");
        if (await Put($"/api/admin/media/{mediaId}/status", new { status = "draft" }) != HttpStatusCode.NoContent) throw new Exception("Media unpublication failed");
        Console.WriteLine("Portrait, résumé, gallery, and sitemap publication checks passed.");
    }
    var savedCookie = handler.CookieContainer.GetCookies(client.BaseAddress!).Cast<Cookie>().Single(cookie => cookie.Name == ".AspNetCore.Cookies");
    if (!savedCookie.HttpOnly || !savedCookie.Secure) throw new Exception("Expected protected HTTPS session cookie");
    using (var noCsrfLogout = await client.PostAsync("/api/auth/logout", null))
        if (noCsrfLogout.StatusCode != HttpStatusCode.BadRequest) throw new Exception("Logout without CSRF succeeded");
    var savedCookieHeader = $"{savedCookie.Name}={savedCookie.Value}";
    using (var resumed = new HttpClient(new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, _, _, _) => true, UseCookies = false }) { BaseAddress = client.BaseAddress })
    {
        resumed.DefaultRequestHeaders.Add("Cookie", savedCookieHeader);
        (await resumed.GetAsync("/api/auth/session")).EnsureSuccessStatusCode();
    }
    using (var logout = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout")) { logout.Headers.Add("X-CSRF-TOKEN", await Csrf()); using var response = await client.SendAsync(logout); if (response.StatusCode != HttpStatusCode.NoContent) throw new Exception("Logout failed"); }
    using (var session = await client.GetAsync("/api/auth/session")) if (session.StatusCode != HttpStatusCode.Unauthorized) throw new Exception("Session survived logout");
    using (var stolenHandler = new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, _, _, _) => true, UseCookies = false }) using (var stolen = new HttpClient(stolenHandler) { BaseAddress = client.BaseAddress }) { stolen.DefaultRequestHeaders.TryAddWithoutValidation("Cookie", savedCookieHeader); using var response = await stolen.GetAsync("/api/auth/session"); if (response.StatusCode != HttpStatusCode.Unauthorized) throw new Exception("Copied cookie survived logout"); }
    Console.WriteLine("Password login, CSRF, session persistence, draft media, anonymous denial, logout and revocation passed.");
}
finally
{
    if (process is { HasExited: false }) { process.Kill(entireProcessTree: true); await process.WaitForExitAsync(); } process?.Dispose();
    if (projectId is not null) { await using var deleteRelations = new SqlCommand("DELETE dbo.project_media WHERE project_id=@id; DELETE dbo.projects WHERE id=@id AND title='Integration <unsafe> project'", db); deleteRelations.Parameters.AddWithValue("@id", projectId.Value); await deleteRelations.ExecuteNonQueryAsync(); }
    if (pdfId is not null) { await using var clearResume = new SqlCommand("UPDATE dbo.public_profile SET resume_media_id=NULL WHERE resume_media_id=@id; DELETE dbo.media_assets WHERE id=@id AND original_name='test.pdf'", db); clearResume.Parameters.AddWithValue("@id", pdfId.Value); await clearResume.ExecuteNonQueryAsync(); }
    if (mediaId is not null) { await using var clearPortrait = new SqlCommand("UPDATE dbo.public_profile SET portrait_media_id=NULL WHERE portrait_media_id=@id; DELETE dbo.media_assets WHERE id=@id AND original_name='test.png'", db); clearPortrait.Parameters.AddWithValue("@id", mediaId.Value); await clearPortrait.ExecuteNonQueryAsync(); }
    await using (var deleteUser = new SqlCommand("DELETE dbo.admin_users WHERE id=@id AND email=@email", db)) { deleteUser.Parameters.AddWithValue("@id", id); deleteUser.Parameters.AddWithValue("@email", email); await deleteUser.ExecuteNonQueryAsync(); }
    // Only delete the fresh test directory after validating its resolved parent and name.
    var resolved = Path.GetFullPath(temporary); var tempRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);
    if (string.Equals(Path.GetDirectoryName(resolved)?.TrimEnd(Path.DirectorySeparatorChar), tempRoot, StringComparison.OrdinalIgnoreCase) && Path.GetFileName(resolved).StartsWith("me10x-auth-test-", StringComparison.Ordinal)) Directory.Delete(resolved, recursive: true);
}
