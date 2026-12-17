using Portfolio.Api.Integrations;
using System.Text;
using Portfolio.Api.Data;
using Portfolio.Api.Security;
using Microsoft.AspNetCore.DataProtection;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Portfolio.Api.Admin;

var startDay = new DateOnly(2023,12,30);
var calendar = Enumerable.Range(0,63).Select(i=>new ActivityDay(startDay.AddDays(i),i==62?0:2,1)).ToDictionary(x=>x.Date);
var summary = ActivityStats.Calculate(calendar,startDay,new DateOnly(2024,3,1));
if (summary.Total!=124 || summary.ThisYear!=120 || summary.Current!=62 || summary.Longest!=62 || summary.Missing!=0)
    throw new Exception("Leap year or year boundary");
calendar.Remove(new DateOnly(2024,2,28));
summary=ActivityStats.Calculate(calendar,startDay,new DateOnly(2024,3,1));
if (summary.Current!=1 || summary.Missing!=1 || summary.Longest!=60) throw new Exception("Missing day");
Console.WriteLine("Streak, leap year and incomplete history checks passed.");
foreach (var (platform, input, expected) in new[] {
    ("GitHub", "", true), ("Email", "dev+work@example.org", true),
    ("Email", "mailto:x@example.org?bcc=x@example.org", false),
    ("Phone", "tel:+91 98765 43210", true), ("Phone", "tel:123;ext=42", false),
    ("WhatsApp", "+91 98765 43210", true), ("WhatsApp", "https://wa.me/919876543210", true),
    ("WhatsApp", "https://whatsapp.com.example.org/", false),
    ("Web", "javascript:alert(1)", false), ("Web", "https://user@example.org", false),
    ("Web", "https://example.org/profile", true)
}) {
    if (SocialDestination.IsValid(platform, input) != expected) throw new Exception($"Invalid social validation result for {platform}");
}
Console.WriteLine("Social destination validation passed.");

if (MediaSignatures.Identify([137,80,78,71,13,10,26,10]) != "image/png") throw new Exception("PNG signature rejected");
if (MediaSignatures.Identify([255,216,255]) != "image/jpeg") throw new Exception("JPEG signature rejected");
if (MediaSignatures.Identify(Encoding.ASCII.GetBytes("RIFF0000WEBP")) != "image/webp") throw new Exception("WebP signature rejected");
if (MediaSignatures.Identify(Encoding.ASCII.GetBytes("%PDF-")) != "application/pdf") throw new Exception("PDF signature rejected");
if (MediaSignatures.Identify(Encoding.ASCII.GetBytes("<svg onload=alert(1)>")) is not null || MediaSignatures.Identify([137,80,78]) is not null) throw new Exception("Invalid media signature accepted");
Console.WriteLine("Allowed and rejected media signature checks passed.");
var temporary = Path.Combine(Path.GetTempPath(), "me10x-keyring-test-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temporary);
try
{
    using var rsa = RSA.Create(2048);
    var request = new CertificateRequest("CN=ME10X key-ring test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
    request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyEncipherment, false));
    using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
    var first = DataProtectionProvider.Create(new DirectoryInfo(temporary), builder => ProtectedKeyRing.Configure(builder, temporary, certificate));
    var secret = RandomNumberGenerator.GetBytes(32);
    var ciphertext2 = first.CreateProtector("SharedSessionTest").Protect(secret);
    if (ciphertext2.AsSpan().IndexOf(secret)>=0) throw new Exception("Protected payload exposed plaintext");
    try { first.CreateProtector("OtherPurpose").Unprotect(ciphertext2); throw new Exception("Protection purpose isolation failed"); }
    catch (CryptographicException) { }
    var second = DataProtectionProvider.Create(new DirectoryInfo(temporary), builder => ProtectedKeyRing.Configure(builder, temporary, certificate));
    if (!CryptographicOperations.FixedTimeEquals(secret, second.CreateProtector("SharedSessionTest").Unprotect(ciphertext2))) throw new Exception("Shared key ring failed across providers");
    var xml = File.ReadAllText(Directory.GetFiles(temporary, "*.xml").Single());
    if (!xml.Contains("encryptedSecret", StringComparison.Ordinal)) throw new Exception("Key ring was not encrypted at rest");
    Console.WriteLine("Certificate-protected shared key-ring checks passed.");
}
finally
{
    var resolved = Path.GetFullPath(temporary); var tempRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);
    if (string.Equals(Path.GetDirectoryName(resolved)?.TrimEnd(Path.DirectorySeparatorChar), tempRoot, StringComparison.OrdinalIgnoreCase) && Path.GetFileName(resolved).StartsWith("me10x-keyring-test-", StringComparison.Ordinal)) Directory.Delete(resolved, recursive: true);
}
var validPng = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
if (!MediaValidation.IsValid(validPng,"image/png","test.png")) throw new Exception("Valid PNG rejected");
if (MediaValidation.IsValid(validPng[..^5],"image/png","test.png")) throw new Exception("Truncated PNG accepted");
var corruptPng=(byte[])validPng.Clone();corruptPng[35]^=1;
if (MediaValidation.IsValid(corruptPng,"image/png","test.png")) throw new Exception("Corrupt PNG accepted");
if (MediaValidation.IsValid(validPng,"image/png","test.pdf")) throw new Exception("Mismatched extension accepted");
var activePdf=System.Text.Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj<</Type/Catalog/OpenAction 2 0 R>>endobj\n%%EOF");
if (MediaValidation.IsValid(activePdf,"application/pdf","test.pdf")) throw new Exception("Active PDF accepted");
Console.WriteLine("Upload structure, CRC, truncation, extension and active PDF checks passed.");
foreach (var path in new[] { "/admin", "/Admin", "/ADMIN/login", "//admin", "/%61dmin", "/%2561dmin", "/projects/../admin" })
    if (!AdminAccessControl.IsAdminShellPath(AdminAccessControl.NormalizePath(path))) throw new Exception($"Admin shell path missed: {path}");
foreach (var path in new[] { "/api/admin", "/API/Admin/skills", "/api/admin/manage/categories", "/projects/../api/admin/profile" })
    if (!AdminAccessControl.IsAdminApiPath(AdminAccessControl.NormalizePath(path))) throw new Exception($"Admin API path missed: {path}");
foreach (var path in new[] { "/", "/projects", "/api/content/projects", "/administrators", "/api/administrators" })
{
    var normalized = AdminAccessControl.NormalizePath(path);
    if (AdminAccessControl.IsAdminShellPath(normalized) || AdminAccessControl.IsAdminApiPath(normalized))
        throw new Exception($"Public path misclassified as admin: {path}");
}
var unauthenticatedAdminClaim = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Admin")]));
var nonAdminPrincipal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()), new Claim(ClaimTypes.Role, "Viewer")], "Cookies"));
var adminPrincipal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()), new Claim(ClaimTypes.Role, "Admin")], "Cookies"));
if (AdminAccessControl.IsAdminPrincipal(null) || AdminAccessControl.IsAdminPrincipal(unauthenticatedAdminClaim) || AdminAccessControl.IsAdminPrincipal(nonAdminPrincipal) || !AdminAccessControl.IsAdminPrincipal(adminPrincipal))
    throw new Exception("Admin principal role enforcement failed");
Console.WriteLine("Admin access-control path canonicalization and role enforcement checks passed.");
if (PortfolioDatabase.ResolveProvider(null, "postgresql://user:pass@ep-demo.ap-southeast-1.aws.neon.tech/neondb?sslmode=require") != DatabaseProviderKind.PostgreSql)
    throw new Exception("PostgreSQL URI provider auto-detection failed");
if (PortfolioDatabase.ResolveProvider(null, @"Server=.\MSSQLSERVER06;Database=ME10XPortfolioDB;Integrated Security=true") != DatabaseProviderKind.SqlServer)
    throw new Exception("SQL Server provider auto-detection failed");
var pgBuilt = PortfolioDatabase.BuildPostgresConnectionString("postgresql://demo:pw@ep-demo.ap-southeast-1.aws.neon.tech/neondb?sslmode=require");
if (!pgBuilt.Contains("SSL Mode=Require", StringComparison.OrdinalIgnoreCase) || !pgBuilt.Contains("Maximum Pool Size=15", StringComparison.OrdinalIgnoreCase))
    throw new Exception($"Unexpected PostgreSQL connection string properties: {pgBuilt}");
var pgSql = PortfolioDatabase.AdaptSql("SELECT CASE WHEN email_visible=1 THEN email END FROM dbo.public_profile WHERE id=1 AND enabled=1 AND portrait_visible=1", true);
if (pgSql.Contains("dbo.", StringComparison.Ordinal) || !pgSql.Contains("id=1", StringComparison.Ordinal) || !pgSql.Contains("enabled=TRUE", StringComparison.Ordinal) || !pgSql.Contains("email_visible=TRUE", StringComparison.Ordinal))
    throw new Exception($"PostgreSQL SQL adaptation failed: {pgSql}");
Console.WriteLine("PostgreSQL provider resolution, pooling defaults, and SQL adaptation checks passed.");
