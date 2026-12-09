using Microsoft.Data.SqlClient;
using System.Security.Cryptography;

// Only the explicitly named development database can be created or modified.
var master = new SqlConnectionStringBuilder { DataSource = @".\MSSQLSERVER06", InitialCatalog = "master", IntegratedSecurity = true, TrustServerCertificate = true, ConnectTimeout = 10 };
await using (var db = new SqlConnection(master.ConnectionString)) {
    await db.OpenAsync();
    await using var exists = new SqlCommand("SELECT DB_ID('ME10XPortfolioDB')", db);
    if (await exists.ExecuteScalarAsync() is DBNull) {
        await using var create = new SqlCommand("CREATE DATABASE [ME10XPortfolioDB]", db);
        await create.ExecuteNonQueryAsync();
        Console.WriteLine("Created ME10XPortfolioDB.");
    }
}
master.InitialCatalog = "ME10XPortfolioDB";
await using var connection = new SqlConnection(master.ConnectionString); await connection.OpenAsync();
await using (var ledger = new SqlCommand("IF OBJECT_ID('dbo.me10x_migrations') IS NULL BEGIN IF EXISTS (SELECT 1 FROM sys.tables WHERE is_ms_shipped=0) THROW 50001, 'Unrecognized nonempty database; refusing migration.', 1; CREATE TABLE dbo.me10x_migrations (name nvarchar(255) NOT NULL PRIMARY KEY, sha256 char(64) NOT NULL, applied_at datetime2 NOT NULL DEFAULT SYSUTCDATETIME()); END", connection)) await ledger.ExecuteNonQueryAsync();
foreach (var path in Directory.GetFiles(Path.Combine("server", "migrations"), "*.sql").OrderBy(p => p, StringComparer.Ordinal)) {
    var name = Path.GetFileName(path); var sql = await File.ReadAllTextAsync(path); var hash = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(sql)));
    await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
    await using var check = new SqlCommand("SELECT sha256 FROM dbo.me10x_migrations WHERE name=@name", connection, transaction); check.Parameters.AddWithValue("@name", name);
    var existing = (string?)await check.ExecuteScalarAsync();
    if (existing is not null) { if (existing != hash) throw new InvalidOperationException($"Applied migration changed: {name}"); await transaction.CommitAsync(); continue; }
    await using var apply = new SqlCommand(sql, connection, transaction); await apply.ExecuteNonQueryAsync();
    await using var record = new SqlCommand("INSERT dbo.me10x_migrations(name,sha256) VALUES(@name,@hash)", connection, transaction); record.Parameters.AddWithValue("@name", name); record.Parameters.AddWithValue("@hash", hash); await record.ExecuteNonQueryAsync(); await transaction.CommitAsync(); Console.WriteLine($"Applied {name}");
}
await using (var check = new SqlCommand("SELECT COUNT(*) FROM dbo.site_sections", connection)) {
    if (Convert.ToInt32(await check.ExecuteScalarAsync()) == 0) {
        var seed = await File.ReadAllTextAsync(Path.Combine("server", "seeds", "001_initial_public_content.sql"));
        await using var command = new SqlCommand(seed, connection); await command.ExecuteNonQueryAsync(); Console.WriteLine("Seeded initial public content.");
    } else Console.WriteLine("Existing section configuration preserved; seed skipped.");
}
await using (var summary = new SqlCommand("SELECT (SELECT COUNT(*) FROM dbo.me10x_migrations), (SELECT COUNT(*) FROM dbo.site_sections WHERE enabled=1), (SELECT COUNT(*) FROM dbo.projects WHERE status='published' AND deleted_at IS NULL), (SELECT COUNT(*) FROM dbo.achievements WHERE status='published')", connection)) {
    await using var reader = await summary.ExecuteReaderAsync(); await reader.ReadAsync(); Console.WriteLine($"Migrations={reader.GetInt32(0)}; enabled sections={reader.GetInt32(1)}; published projects={reader.GetInt32(2)}; published achievements={reader.GetInt32(3)}");
}
