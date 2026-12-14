using System.Text;
using Portfolio.Api.Data;
using Portfolio.Api.Security;
using Microsoft.AspNetCore.DataProtection;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Portfolio.Api.Admin;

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

// RFC 6238 Appendix B: 59 seconds, SHA-1, eight-digit result 94287082;
// the six-digit truncation is 287082.
var secret = Encoding.ASCII.GetBytes("12345678901234567890");
var time = DateTimeOffset.FromUnixTimeSeconds(59);
if (Totp.Verify(secret, "287082", time, null) != 1) throw new Exception("RFC vector failed");
if (Totp.Verify(secret, "287082", time, 1) is not null) throw new Exception("Replay was accepted");
if (Totp.Verify(secret, "287083", time, null) is not null) throw new Exception("Invalid code was accepted");
if (Totp.Verify(secret, "２８７０８２", time, null) is not null) throw new Exception("Non-ASCII input was accepted");
Console.WriteLine("TOTP known vector, replay and invalid-code checks passed.");
var protection = new MfaSecrets(new EphemeralDataProtectionProvider());
var owner = Guid.NewGuid(); var other = Guid.NewGuid(); var generated = protection.Generate();
var ciphertext = protection.Protect(owner, generated);
if (ciphertext.AsSpan().IndexOf(generated) >= 0) throw new Exception("Secret visible in protected output");
if (!CryptographicOperations.FixedTimeEquals(generated, protection.Unprotect(owner, ciphertext))) throw new Exception("MFA secret roundtrip failed");
try { protection.Unprotect(other, ciphertext); throw new Exception("A different account decrypted the secret"); } catch (CryptographicException) { }
Console.WriteLine("MFA secret protection and account isolation checks passed.");
var enrollment = new MfaEnrollment(protection);
var pending = enrollment.Begin(owner);
if (pending.Secret.Length != 20 || pending.ProtectedSecret.Length == 0) throw new Exception("Enrollment did not create a secret");
if (enrollment.Confirm(other, pending.ProtectedSecret, "123456", time) is not null) throw new Exception("Other account confirmed enrollment");
var protectedKnown = protection.Protect(owner, secret);
if (enrollment.Confirm(owner, protectedKnown, "287082", time) != 1) throw new Exception("Enrollment confirmation failed");
CryptographicOperations.ZeroMemory(pending.Secret);
Console.WriteLine("MFA enrollment confirmation primitive checks passed.");
var recovery = RecoveryCodes.Generate();
if (recovery.Length != 32 || RecoveryCodes.Hash(recovery)?.Length != 32 || RecoveryCodes.Hash("invalid") is not null) throw new Exception("Recovery code checks failed");
Console.WriteLine("Recovery code generation and validation checks passed.");
if (Base32.Encode(Encoding.ASCII.GetBytes("foo")) != "MZXW6" || Base32.Encode([]) != "") throw new Exception("Base32 encoding failed");
Console.WriteLine("Authenticator secret encoding checks passed.");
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
    var ciphertext2 = new MfaSecrets(first).Protect(owner, secret);
    var second = DataProtectionProvider.Create(new DirectoryInfo(temporary), builder => ProtectedKeyRing.Configure(builder, temporary, certificate));
    if (!CryptographicOperations.FixedTimeEquals(secret, new MfaSecrets(second).Unprotect(owner, ciphertext2))) throw new Exception("Shared key ring failed across providers");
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
