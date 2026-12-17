using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using Npgsql;
using Portfolio.Api.Data;
using PostgresMigrate;

// Safe, non-destructive PostgreSQL schema migration & SQL Server -> Neon PostgreSQL data transfer utility.
// Usage:
//   dotnet run --project server/PostgresMigrate -- --migrate
//   dotnet run --project server/PostgresMigrate -- --dry-run
//   dotnet run --project server/PostgresMigrate -- --transfer
//   dotnet run --project server/PostgresMigrate -- --verify
//   dotnet run --project server/PostgresMigrate -- --audit
//   dotnet run --project server/PostgresMigrate -- --self-test

if (args.Length != 1 || args[0] is not ("--migrate" or "--transfer" or "--dry-run" or "--verify" or "--audit" or "--self-test"))
{
    Console.Error.WriteLine("Usage: dotnet run --project server/PostgresMigrate -- [--migrate | --dry-run | --transfer | --verify | --audit | --self-test]");
    return 1;
}

var mode = args[0];

if (mode == "--self-test")
{
    MediaIntegrityVerifier.RunRegressionTests();
    SchemaTransferPlanner.RunRegressionTests();
    return 0;
}

if (mode == "--audit")
{
    return await NeonAuditRunner.RunAsync(ResolveMigrationsDir());
}

static string ResolveMigrationsDir()
{
    var candidates = new[]
    {
        Path.Combine(Directory.GetCurrentDirectory(), "server", "migrations-postgres"),
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "migrations-postgres"))
    };
    return candidates.FirstOrDefault(Directory.Exists)
        ?? throw new DirectoryNotFoundException("Unable to locate server/migrations-postgres directory.");
}

static string ResolveTargetConnection()
{
    var raw = Environment.GetEnvironmentVariable("TARGET_POSTGRES_CONNECTION")
        ?? Environment.GetEnvironmentVariable("DATABASE_URL");
    if (string.IsNullOrWhiteSpace(raw))
        throw new InvalidOperationException("Set TARGET_POSTGRES_CONNECTION or DATABASE_URL to your Neon direct PostgreSQL connection string.");
    return PortfolioDatabase.BuildPostgresConnectionString(raw);
}

static string ResolveSourceConnection()
{
    var raw = Environment.GetEnvironmentVariable("SOURCE_SQLSERVER_CONNECTION")
        ?? Environment.GetEnvironmentVariable("ConnectionStrings__Portfolio")
        ?? @"Server=.\MSSQLSERVER06;Database=ME10XPortfolioDB;Integrated Security=true;TrustServerCertificate=true";
    var sb = new SqlConnectionStringBuilder(raw)
    {
        ApplicationIntent = ApplicationIntent.ReadOnly,
        ConnectTimeout = 15
    };
    return sb.ConnectionString;
}

if (mode == "--migrate")
{
    var migrationsDir = ResolveMigrationsDir();
    var targetCs = ResolveTargetConnection();
    await using var pg = new NpgsqlConnection(targetCs);
    await pg.OpenAsync();

    await using (var ledgerCheck = new NpgsqlCommand(@"
        DO $$
        BEGIN
            IF to_regclass('public.me10x_migrations') IS NULL THEN
                IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE') THEN
                    RAISE EXCEPTION 'Unrecognized non-empty schema without me10x_migrations ledger; refusing migration.';
                END IF;
                CREATE TABLE public.me10x_migrations (
                    name varchar(255) PRIMARY KEY,
                    sha256 char(64) NOT NULL,
                    applied_at timestamptz NOT NULL DEFAULT NOW()
                );
            END IF;
        END $$;", pg))
    {
        await ledgerCheck.ExecuteNonQueryAsync();
    }

    var files = Directory.GetFiles(migrationsDir, "*.sql").OrderBy(p => p, StringComparer.Ordinal).ToArray();
    if (files.Length == 0) throw new InvalidOperationException("No PostgreSQL migration scripts found.");

    foreach (var file in files)
    {
        var name = Path.GetFileName(file);
        var sql = await File.ReadAllTextAsync(file);
        var hash = MediaIntegrityVerifier.ComputeMigrationSha256(sql);

        await using var tx = await pg.BeginTransactionAsync();
        string? existingHash;
        await using (var check = new NpgsqlCommand("SELECT sha256 FROM public.me10x_migrations WHERE name=@name", pg, tx))
        {
            check.Parameters.AddWithValue("@name", name);
            existingHash = (string?)await check.ExecuteScalarAsync();
        }

        if (existingHash is not null)
        {
            if (!string.Equals(existingHash, hash, StringComparison.Ordinal))
                throw new InvalidOperationException($"Applied migration checksum mismatch for '{name}'. Refusing to modify history.");
            Console.WriteLine($"Already applied: {name}");
            await tx.CommitAsync();
            continue;
        }

        await using (var apply = new NpgsqlCommand(sql, pg, tx))
            await apply.ExecuteNonQueryAsync();

        await using (var record = new NpgsqlCommand("INSERT INTO public.me10x_migrations(name, sha256) VALUES (@name, @hash)", pg, tx))
        {
            record.Parameters.AddWithValue("@name", name);
            record.Parameters.AddWithValue("@hash", hash);
            await record.ExecuteNonQueryAsync();
        }

        await tx.CommitAsync();
        Console.WriteLine($"Applied PostgreSQL migration: {name}");
    }

    Console.WriteLine("PostgreSQL schema migrations are up to date.");
    return 0;
}

var sourceCs = ResolveSourceConnection();
var pgCs = ResolveTargetConnection();

await using var sqlDb = new SqlConnection(sourceCs);
await sqlDb.OpenAsync();

await using var pgDb = new NpgsqlConnection(pgCs);
await pgDb.OpenAsync();

var tables = await SchemaTransferPlanner.ResolveTablesAsync(sqlDb, pgDb);

static async Task<bool> VerifyCountsAndMediaAsync(SqlConnection src, NpgsqlConnection dst, TableSpec[] specs, NpgsqlTransaction? tx = null)
{
    var allMatched = true;
    Console.WriteLine($"{"Table",-24} {"SQL Server",12} {"PostgreSQL",12} {"Match",8}");
    Console.WriteLine(new string('-', 60));
    foreach (var t in specs)
    {
        await using var srcCmd = new SqlCommand($"SELECT COUNT(*) FROM dbo.{t.Name}", src);
        var srcCount = Convert.ToInt64(await srcCmd.ExecuteScalarAsync());
        await using var dstCmd = new NpgsqlCommand($"SELECT COUNT(*) FROM public.{t.Name}", dst, tx);
        var dstCount = Convert.ToInt64(await dstCmd.ExecuteScalarAsync());
        var ok = srcCount == dstCount;
        if (!ok) allMatched = false;
        Console.WriteLine($"{t.Name,-24} {srcCount,12} {dstCount,12} {(ok ? "OK" : "MISMATCH"),8}");
    }

    var srcMedia = await MediaIntegrityVerifier.ReadSqlServerAsync(src);
    var dstMedia = await MediaIntegrityVerifier.ReadPostgresAsync(dst, tx);
    var mediaResult = MediaIntegrityVerifier.Compare(srcMedia, dstMedia);
    MediaIntegrityVerifier.PrintReport(mediaResult);
    if (!mediaResult.Matched) allMatched = false;
    return allMatched;
}

if (mode == "--verify")
{
    var matched = await VerifyCountsAndMediaAsync(sqlDb, pgDb, tables);
    return matched ? 0 : 2;
}

// Check destination readiness & prevent silent overwrites.
var existingDestRows = new List<string>();
foreach (var t in tables)
{
    await using var existsCmd = new NpgsqlCommand("SELECT to_regclass(@tbl) IS NOT NULL", pgDb);
    existsCmd.Parameters.AddWithValue("@tbl", $"public.{t.Name}");
    if (Convert.ToBoolean(await existsCmd.ExecuteScalarAsync()) != true)
        throw new InvalidOperationException($"Destination table public.{t.Name} does not exist. Run '--migrate' first.");

    await using var countCmd = new NpgsqlCommand($"SELECT COUNT(*) FROM public.{t.Name}", pgDb);
    var cnt = Convert.ToInt64(await countCmd.ExecuteScalarAsync());
    if (cnt > 0) existingDestRows.Add($"{t.Name} ({cnt} rows)");
}

if (existingDestRows.Count > 0)
{
    Console.Error.WriteLine("Refusing to overwrite non-empty destination PostgreSQL tables:");
    foreach (var item in existingDestRows) Console.Error.WriteLine($"  - {item}");
    return 1;
}

if (mode == "--dry-run")
{
    Console.WriteLine("DRY RUN: Reading source SQL Server (no destination writes will occur).");
    long totalRows = 0;
    foreach (var t in tables)
    {
        await using var countCmd = new SqlCommand($"SELECT COUNT(*) FROM dbo.{t.Name}", sqlDb);
        var cnt = Convert.ToInt64(await countCmd.ExecuteScalarAsync());
        totalRows += cnt;
        Console.WriteLine($"  {t.Name,-24}: {cnt} rows ready");
    }
    var mediaEntries = await MediaIntegrityVerifier.ReadSqlServerAsync(sqlDb);
    var mediaBytes = mediaEntries.Sum(e => e.ByteLength);
    var mediaSha256 = MediaIntegrityVerifier.ComputeAggregateSha256(mediaEntries);
    Console.WriteLine($"Dry-run complete: {totalRows} total rows across {tables.Length} tables; media={mediaEntries.Count} files ({mediaBytes} bytes, sha256={mediaSha256[..12]}...). Destination PostgreSQL is schema-ready and empty.");
    return 0;
}

// Execute full transactional data transfer.
await using var pgTx = await pgDb.BeginTransactionAsync();
try
{
    foreach (var t in tables)
    {
        var cols = string.Join(", ", t.Columns);
        var paramNames = string.Join(", ", t.Columns.Select(c => "@" + c));
        var insertSql = $"INSERT INTO public.{t.Name} ({cols}) VALUES ({paramNames})";

        await using var selectCmd = new SqlCommand($"SELECT {cols} FROM dbo.{t.Name}", sqlDb);
        await using var reader = await selectCmd.ExecuteReaderAsync(CommandBehavior.SequentialAccess);
        long inserted = 0;

        while (await reader.ReadAsync())
        {
            await using var insertCmd = new NpgsqlCommand(insertSql, pgDb, pgTx);
            for (var i = 0; i < t.Columns.Length; i++)
            {
                var col = t.Columns[i];
                var dbType = t.Types[i];
                object? rawVal = await reader.IsDBNullAsync(i) ? null : reader.GetValue(i);
                object paramVal = DBNull.Value;

                if (rawVal is not null)
                {
                    paramVal = dbType switch
                    {
                        DbType.DateTimeOffset => new DateTimeOffset(DateTime.SpecifyKind((DateTime)rawVal, DateTimeKind.Utc), TimeSpan.Zero),
                        DbType.Date => DateOnly.FromDateTime((DateTime)rawVal),
                        DbType.Int16 => Convert.ToInt16(rawVal),
                        _ => rawVal
                    };
                }

                var p = insertCmd.Parameters.Add("@" + col, ToNpgsqlDbType(dbType));
                p.Value = paramVal;
            }

            try
            {
                await insertCmd.ExecuteNonQueryAsync();
            }
            catch (PostgresException pgEx) when (pgEx.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                throw new InvalidOperationException($"Duplicate key conflict detected in table '{t.Name}'. Aborting transaction without partial writes.", pgEx);
            }
            inserted++;
        }

        Console.WriteLine($"Transferred {t.Name,-24}: {inserted} rows");
    }

    // Reset any PostgreSQL serial/identity sequences if present.
    await using (var seqCmd = new NpgsqlCommand(@"
        DO $$
        DECLARE r RECORD;
        BEGIN
            FOR r IN
                SELECT table_name, column_name, pg_get_serial_sequence('public.' || table_name, column_name) AS seq_name
                FROM information_schema.columns
                WHERE table_schema = 'public'
            LOOP
                IF r.seq_name IS NOT NULL THEN
                    EXECUTE format('SELECT setval(%L, COALESCE((SELECT MAX(%I) FROM public.%I), 1), (SELECT COUNT(*) > 0 FROM public.%I))',
                        r.seq_name, r.column_name, r.table_name, r.table_name);
                END IF;
            END LOOP;
        END $$;", pgDb, pgTx))
    {
        await seqCmd.ExecuteNonQueryAsync();
    }

    var verified = await VerifyCountsAndMediaAsync(sqlDb, pgDb, tables, pgTx);
    if (!verified)
        throw new InvalidOperationException("Post-transfer count or binary checksum verification failed. Rolling back transaction.");

    await pgTx.CommitAsync();
    Console.WriteLine("Data transfer committed and verified successfully.");
    return 0;
}
catch
{
    await pgTx.RollbackAsync();
    Console.Error.WriteLine("Data transfer failed and was rolled back cleanly.");
    throw;
}

static NpgsqlTypes.NpgsqlDbType ToNpgsqlDbType(DbType type) => type switch
{
    DbType.Guid => NpgsqlTypes.NpgsqlDbType.Uuid,
    DbType.Boolean => NpgsqlTypes.NpgsqlDbType.Boolean,
    DbType.Int16 => NpgsqlTypes.NpgsqlDbType.Smallint,
    DbType.Int32 => NpgsqlTypes.NpgsqlDbType.Integer,
    DbType.Int64 => NpgsqlTypes.NpgsqlDbType.Bigint,
    DbType.Binary => NpgsqlTypes.NpgsqlDbType.Bytea,
    DbType.Date => NpgsqlTypes.NpgsqlDbType.Date,
    DbType.DateTimeOffset => NpgsqlTypes.NpgsqlDbType.TimestampTz,
    _ => NpgsqlTypes.NpgsqlDbType.Text
};
