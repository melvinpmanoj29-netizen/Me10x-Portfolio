using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text;

// Deliberately interactive: credentials are never accepted as command arguments or logged.
if (Console.IsInputRedirected || Console.IsOutputRedirected) throw new InvalidOperationException("An interactive private terminal is required; do not record the session.");
var mode = args.Length == 0 ? "--setup" : args[0];
if (args.Length > 1 || mode is not ("--setup" or "--create" or "--activate")) throw new ArgumentException("Use --setup, --create, or --activate.");
var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
if (environment is not ("Testing" or "Development")) throw new InvalidOperationException("Provisioning is restricted to Development and Testing.");

static string? ResolveConnectionString(string env)
{
    var fromEnv = Environment.GetEnvironmentVariable("ConnectionStrings__Portfolio");
    if (!string.IsNullOrWhiteSpace(fromEnv)) return fromEnv;
    if (env != "Development") return null;
    var candidates = new[]
    {
        Path.Combine(Directory.GetCurrentDirectory(), "server", "Portfolio.Api", "appsettings.Development.json"),
        Path.Combine(Directory.GetCurrentDirectory(), "appsettings.Development.json"),
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Portfolio.Api", "appsettings.Development.json"))
    };
    var configPath = candidates.FirstOrDefault(File.Exists);
    if (configPath is null) return null;
    var config = new ConfigurationBuilder().AddJsonFile(configPath, optional: true).Build();
    return config.GetConnectionString("Portfolio");
}

var connectionString = ResolveConnectionString(environment);
if (string.IsNullOrWhiteSpace(connectionString)) throw new InvalidOperationException("Configure ConnectionStrings__Portfolio in the process environment or server/Portfolio.Api/appsettings.Development.json.");

static string ReadSecret(string prompt)
{
    Console.Write(prompt);
    var value = new StringBuilder();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter) break;
        if (key.Key == ConsoleKey.Backspace) { if (value.Length > 0) value.Length--; }
        else if (!char.IsControl(key.KeyChar) && value.Length < 1024) value.Append(key.KeyChar);
    }
    Console.WriteLine();
    return value.ToString();
}

await using var db = new SqlConnection(connectionString);
await db.OpenAsync();

if (mode is "--setup" or "--create")
{
    await using var countCmd = new SqlCommand("SELECT COUNT(*) FROM dbo.admin_users", db);
    if (Convert.ToInt32(await countCmd.ExecuteScalarAsync()) > 0)
    {
        Console.Error.WriteLine("An administrator account already exists. Duplicate provisioning is prevented.");
        Environment.ExitCode = 1;
        return;
    }

    Console.Write("Administrator email: ");
    var email = Console.ReadLine()?.Trim();
    if (string.IsNullOrWhiteSpace(email) || email.Length > 254 || !new EmailAddressAttribute().IsValid(email)) throw new ArgumentException("Invalid email address.");
    var password = ReadSecret("Password (at least 8 characters): ");
    var confirmation = ReadSecret("Confirm password: ");
    if (password.Length < 8 || password != confirmation) throw new ArgumentException("Password is too short or confirmation does not match.");

    var id = Guid.NewGuid();
    var hash = new PasswordHasher<string>().HashPassword(id.ToString(), password);
    var enabled = mode == "--setup";
    await using var command = new SqlCommand("INSERT dbo.admin_users(id,email,password_hash,enabled) VALUES (@id,@email,@hash,@enabled)", db);
    command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
    command.Parameters.Add("@email", SqlDbType.NVarChar, 254).Value = email;
    command.Parameters.Add("@hash", SqlDbType.NVarChar, 1024).Value = hash;
    command.Parameters.Add("@enabled", SqlDbType.Bit).Value = enabled;
    await command.ExecuteNonQueryAsync();
    Console.WriteLine(enabled ? "Administrator account created and activated for local Development." : "Disabled administrator record created.");
    return;
}

Console.Write("Administrator email: ");
var targetEmail = Console.ReadLine()?.Trim();
if (string.IsNullOrWhiteSpace(targetEmail) || targetEmail.Length > 254 || !new EmailAddressAttribute().IsValid(targetEmail)) throw new ArgumentException("Invalid email address.");
var targetPassword = ReadSecret("Password: ");

Guid adminId;
await using (var lookup = new SqlCommand("SELECT id,password_hash,enabled FROM dbo.admin_users WHERE email=@email", db))
{
    lookup.Parameters.Add("@email", SqlDbType.NVarChar, 254).Value = targetEmail;
    await using var reader = await lookup.ExecuteReaderAsync();
    if (!await reader.ReadAsync()) throw new InvalidOperationException("Unable to complete the operation.");
    adminId = reader.GetGuid(0);
    var alreadyEnabled = reader.GetBoolean(2);
    if (alreadyEnabled || new PasswordHasher<string>().VerifyHashedPassword(adminId.ToString(), reader.GetString(1), targetPassword) == PasswordVerificationResult.Failed)
        throw new InvalidOperationException("Unable to complete the operation.");
}

await using (var activate = new SqlCommand("UPDATE dbo.admin_users SET enabled=1,session_version=session_version+1 WHERE id=@id AND enabled=0", db))
{
    activate.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = adminId;
    if (await activate.ExecuteNonQueryAsync() != 1) throw new InvalidOperationException("Unable to complete the operation.");
}
Console.WriteLine("Administrator account activated.");
