using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Portfolio.Api.Security;
using Microsoft.Extensions.DependencyInjection;

// Deliberately interactive: credentials are never accepted as command arguments or logged.
if (Console.IsInputRedirected || Console.IsOutputRedirected) throw new InvalidOperationException("An interactive private terminal is required; do not record the session.");
var mode = args.Length == 0 ? "--create" : args[0];
if (args.Length > 1 || mode is not ("--create" or "--enroll" or "--activate" or "--recover")) throw new ArgumentException("Use --create, --enroll, --activate, or --recover.");
var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
if (environment is not ("Testing" or "Development")) throw new InvalidOperationException("Provisioning is restricted to Development and Testing.");
var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Portfolio");
if (string.IsNullOrWhiteSpace(connectionString)) throw new InvalidOperationException("Configure ConnectionStrings__Portfolio in the process environment.");
Console.Write("Administrator email: "); var email = Console.ReadLine()?.Trim();
if (string.IsNullOrWhiteSpace(email) || email.Length > 254 || !new EmailAddressAttribute().IsValid(email)) throw new ArgumentException("Invalid email address.");
string ReadSecret(string prompt) {
    Console.Write(prompt); var value = new StringBuilder();
    while (true) { var key = Console.ReadKey(intercept: true); if (key.Key == ConsoleKey.Enter) break; if (key.Key == ConsoleKey.Backspace) { if (value.Length > 0) value.Length--; } else if (!char.IsControl(key.KeyChar) && value.Length < 1024) value.Append(key.KeyChar); }
    Console.WriteLine(); return value.ToString();
}
var password = ReadSecret(mode == "--create" ? "Password (at least 15 characters): " : "Password: ");
await using var db = new SqlConnection(connectionString); await db.OpenAsync();
if (mode == "--create")
{
    var confirmation = ReadSecret("Confirm password: "); if (password.Length < 15 || password != confirmation) throw new ArgumentException("Password is too short or confirmation does not match.");
    var id = Guid.NewGuid(); var hash = new PasswordHasher<string>().HashPassword(id.ToString(), password);
    await using var command = new SqlCommand("INSERT dbo.admin_users(id,email,password_hash,enabled) VALUES (@id,@email,@hash,0)", db);
    command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id; command.Parameters.Add("@email", SqlDbType.NVarChar, 254).Value = email; command.Parameters.Add("@hash", SqlDbType.NVarChar, 1024).Value = hash; await command.ExecuteNonQueryAsync();
    Console.WriteLine("Disabled administrator record created."); return;
}
Guid adminId;
await using (var lookup = new SqlCommand("SELECT id,password_hash,enabled,mfa_confirmed,mfa_secret_protected FROM dbo.admin_users WHERE email=@email", db))
{
    lookup.Parameters.Add("@email", SqlDbType.NVarChar, 254).Value = email;
    await using var reader = await lookup.ExecuteReaderAsync();
    if (!await reader.ReadAsync()) throw new InvalidOperationException("Unable to complete the operation.");
    adminId = reader.GetGuid(0); var enabled = reader.GetBoolean(2); var confirmed = reader.GetBoolean(3); var hasSecret = !reader.IsDBNull(4);
    if (new PasswordHasher<string>().VerifyHashedPassword(adminId.ToString(), reader.GetString(1), password) == PasswordVerificationResult.Failed || (mode == "--enroll" && (enabled || confirmed || hasSecret)) || (mode == "--activate" && (enabled || !confirmed || !hasSecret)) || (mode == "--recover" && (!enabled || !confirmed))) throw new InvalidOperationException("Unable to complete the operation.");
}
var keyDirectory = Environment.GetEnvironmentVariable("Security__KeyRingDirectory");
using var services = new ServiceCollection().AddDataProtection().SetApplicationName(ProtectedKeyRing.ApplicationName).Services.BuildServiceProvider();
using var certificate = string.IsNullOrWhiteSpace(keyDirectory) ? null : ProtectedKeyRing.LoadCertificate(Environment.GetEnvironmentVariable("Security__KeyCertificatePath"), Environment.GetEnvironmentVariable("Security__KeyCertificatePassword"));
IDataProtectionProvider provider = certificate is null ? services.GetRequiredService<IDataProtectionProvider>() : DataProtectionProvider.Create(new DirectoryInfo(keyDirectory!), builder => ProtectedKeyRing.Configure(builder, keyDirectory, certificate));
var secrets = new MfaSecrets(provider); var bootstrap = new AdminBootstrap(secrets);
if (mode == "--enroll")
{
    var enrollment = new MfaEnrollment(secrets); var pending = enrollment.Begin(adminId);
    try
    {
        Console.WriteLine("In a private terminal, add this secret to your authenticator. Do not share or record it:");
        Console.WriteLine(Base32.Encode(pending.Secret));
        var recovery = Enumerable.Range(0, 10).Select(_ => RecoveryCodes.Generate()).ToArray();
        Console.WriteLine("Store these one-time recovery codes securely. They will not be shown again:");
        foreach (var code in recovery) Console.WriteLine(code);
        Console.Write("Type SAVED after recording them, or anything else to cancel: "); if (Console.ReadLine() != "SAVED") { Console.WriteLine("Cancelled; no changes were saved."); return; }
        var codeValue = ReadSecret("Current six-digit authenticator code: ");
        if (!await bootstrap.EnrollAsync(db, adminId, password, pending.ProtectedSecret, codeValue, recovery, DateTimeOffset.UtcNow, default)) throw new InvalidOperationException("Enrollment failed; discard the displayed recovery codes.");
        Console.WriteLine("MFA enrollment confirmed. The account is still disabled; use a fresh code for --activate.");
    }
    finally { CryptographicOperations.ZeroMemory(pending.Secret); }
}
else if (mode == "--activate")
{
    var code = ReadSecret("Fresh six-digit authenticator code: ");
    if (!await bootstrap.ActivateAsync(db, adminId, password, code, DateTimeOffset.UtcNow, default)) throw new InvalidOperationException("Unable to complete the operation.");
    Console.WriteLine("Account activated. Production login remains disabled.");
}
else
{
    var code = ReadSecret("One-time recovery code: ").Trim().ToUpperInvariant();
    if (!await bootstrap.RecoverAsync(db, adminId, password, code, default)) throw new InvalidOperationException("Unable to complete the operation.");
    Console.WriteLine("Account disabled and sessions revoked. Re-enroll MFA before reactivation.");
}
