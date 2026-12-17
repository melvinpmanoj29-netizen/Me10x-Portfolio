using System.Data;
using System.Data.Common;
using System.Net.Sockets;
using Microsoft.Data.SqlClient;
using Npgsql;

namespace Portfolio.Api.Data;

public enum DatabaseProviderKind
{
    SqlServer,
    PostgreSql
}

/// <summary>Dual-provider ADO.NET database gateway supporting local SQL Server and production Neon PostgreSQL.</summary>
public sealed class PortfolioDatabase : IAsyncDisposable
{
    private readonly string? _sqlServerConnectionString;
    private readonly NpgsqlDataSource? _postgresDataSource;

    public DatabaseProviderKind Provider { get; }
    public bool IsConfigured => Provider == DatabaseProviderKind.PostgreSql
        ? _postgresDataSource is not null
        : !string.IsNullOrWhiteSpace(_sqlServerConnectionString);

    public PortfolioDatabase(IConfiguration configuration)
    {
        var raw = configuration.GetConnectionString("Portfolio");
        if (string.IsNullOrWhiteSpace(raw))
        {
            raw = configuration["DATABASE_URL"];
        }

        Provider = ResolveProvider(configuration["Database:Provider"], raw);
        if (string.IsNullOrWhiteSpace(raw)) return;

        if (Provider == DatabaseProviderKind.PostgreSql)
        {
            var connString = BuildPostgresConnectionString(raw);
            _postgresDataSource = NpgsqlDataSource.Create(connString);
        }
        else
        {
            _sqlServerConnectionString = raw;
        }
    }

    public static DatabaseProviderKind ResolveProvider(string? configuredProvider, string? rawConnectionString)
    {
        if (string.Equals(configuredProvider, "PostgreSql", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(configuredProvider, "Postgres", StringComparison.OrdinalIgnoreCase))
        {
            return DatabaseProviderKind.PostgreSql;
        }
        if (string.Equals(configuredProvider, "SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            return DatabaseProviderKind.SqlServer;
        }
        if (!string.IsNullOrWhiteSpace(rawConnectionString))
        {
            var trimmed = rawConnectionString.Trim();
            if (trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Contains("Host=", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Contains("Username=", StringComparison.OrdinalIgnoreCase))
            {
                return DatabaseProviderKind.PostgreSql;
            }
        }
        return DatabaseProviderKind.SqlServer;
    }

    public static string BuildPostgresConnectionString(string raw)
    {
        var builder = new NpgsqlConnectionStringBuilder();
        var trimmed = raw.Trim();
        if (trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            var uri = new Uri(trimmed);
            builder.Host = uri.Host;
            if (uri.Port > 0) builder.Port = uri.Port;
            var dbName = uri.AbsolutePath.Trim('/');
            if (!string.IsNullOrWhiteSpace(dbName)) builder.Database = Uri.UnescapeDataString(dbName);
            if (!string.IsNullOrEmpty(uri.UserInfo))
            {
                var parts = uri.UserInfo.Split(':', 2);
                builder.Username = Uri.UnescapeDataString(parts[0]);
                if (parts.Length == 2) builder.Password = Uri.UnescapeDataString(parts[1]);
            }

            if (!string.IsNullOrEmpty(uri.Query))
            {
                foreach (var pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
                {
                    var kv = pair.Split('=', 2);
                    var key = Uri.UnescapeDataString(kv[0]).Trim().ToLowerInvariant();
                    var val = kv.Length == 2 ? Uri.UnescapeDataString(kv[1]).Trim() : "";
                    switch (key)
                    {
                        case "sslmode":
                            if (Enum.TryParse<SslMode>(val, true, out var mode)) builder.SslMode = mode;
                            break;
                        case "channel_binding":
                            if (Enum.TryParse<ChannelBinding>(val, true, out var cb)) builder.ChannelBinding = cb;
                            break;
                    }
                }
            }
        }
        else
        {
            builder.ConnectionString = trimmed;
        }

        // Neon free-tier safe defaults unless overridden in the connection string.
        if (builder.SslMode == SslMode.Prefer) builder.SslMode = SslMode.Require;
        if (!trimmed.Contains("MaxPoolSize", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.Contains("Maximum Pool Size", StringComparison.OrdinalIgnoreCase))
            builder.MaxPoolSize = 15;
        if (!trimmed.Contains("MinPoolSize", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.Contains("Minimum Pool Size", StringComparison.OrdinalIgnoreCase))
            builder.MinPoolSize = 0;
        if (!trimmed.Contains("ConnectionIdleLifetime", StringComparison.OrdinalIgnoreCase))
            builder.ConnectionIdleLifetime = 300;
        if (!trimmed.Contains("ConnectionPruningInterval", StringComparison.OrdinalIgnoreCase))
            builder.ConnectionPruningInterval = 10;
        if (!trimmed.Contains("Timeout=", StringComparison.OrdinalIgnoreCase))
            builder.Timeout = 15;
        if (!trimmed.Contains("CommandTimeout", StringComparison.OrdinalIgnoreCase))
            builder.CommandTimeout = 30;
        if (!trimmed.Contains("KeepAlive", StringComparison.OrdinalIgnoreCase))
            builder.KeepAlive = 30;

        return builder.ConnectionString;
    }

    public async Task<DbConnection> OpenConnectionAsync(CancellationToken ct)
    {
        if (!IsConfigured)
            throw new InvalidOperationException("Database connection string is not configured.");

        const int maxAttempts = 3;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (Provider == DatabaseProviderKind.PostgreSql)
                {
                    return await _postgresDataSource!.OpenConnectionAsync(ct);
                }
                var sqlConnection = new SqlConnection(_sqlServerConnectionString);
                await sqlConnection.OpenAsync(ct);
                return sqlConnection;
            }
            catch (Exception ex) when (attempt < maxAttempts && !ct.IsCancellationRequested && IsTransient(ex))
            {
                await Task.Delay(attempt == 1 ? 400 : 1000, ct);
            }
        }
    }

    public static bool IsTransient(Exception ex) => ex switch
    {
        NpgsqlException pgEx => pgEx.IsTransient || pgEx.InnerException is TimeoutException or SocketException,
        SqlException sqlEx => sqlEx.Number is -2 or 4060 or 40197 or 40501 or 40613 or 49918 or 49919 or 49920,
        TimeoutException => true,
        _ => false
    };

    public static bool IsUniqueOrForeignKeyViolation(DbException ex) => ex switch
    {
        SqlException sqlEx => sqlEx.Number is 2601 or 2627 or 547,
        PostgresException pgEx => pgEx.SqlState is PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.ForeignKeyViolation,
        _ => false
    };

    public static bool IsForeignKeyViolation(DbException ex) => ex switch
    {
        SqlException sqlEx => sqlEx.Number == 547,
        PostgresException pgEx => pgEx.SqlState == PostgresErrorCodes.ForeignKeyViolation,
        _ => false
    };

    public static DbCommand CreateCommand(DbConnection connection, string sql, DbTransaction? transaction = null)
    {
        var command = connection.CreateCommand();
        command.CommandText = AdaptSql(sql, connection is NpgsqlConnection);
        if (transaction is not null) command.Transaction = transaction;
        return command;
    }

    public static string AdaptSql(string sql, bool isPostgres)
    {
        if (!isPostgres) return sql;

        var adapted = sql
            .Replace("dbo.", string.Empty, StringComparison.Ordinal)
            .Replace("WITH (UPDLOCK,ROWLOCK)", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("WITH (UPDLOCK,HOLDLOCK)", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("DATEADD(minute,15,SYSUTCDATETIME())", "(NOW() + INTERVAL '15 minutes')", StringComparison.OrdinalIgnoreCase)
            .Replace("DATEADD(minute, 15, SYSUTCDATETIME())", "(NOW() + INTERVAL '15 minutes')", StringComparison.OrdinalIgnoreCase)
            .Replace("DATEADD(minute,-15,SYSUTCDATETIME())", "(NOW() - INTERVAL '15 minutes')", StringComparison.OrdinalIgnoreCase)
            .Replace("DATEADD(minute, -15, SYSUTCDATETIME())", "(NOW() - INTERVAL '15 minutes')", StringComparison.OrdinalIgnoreCase)
            .Replace("DATEADD(second,-2,SYSUTCDATETIME())", "(NOW() - INTERVAL '2 seconds')", StringComparison.OrdinalIgnoreCase)
            .Replace("DATEADD(second, -2, SYSUTCDATETIME())", "(NOW() - INTERVAL '2 seconds')", StringComparison.OrdinalIgnoreCase)
            .Replace("SYSUTCDATETIME()", "NOW()", StringComparison.OrdinalIgnoreCase)
            .Replace("LEN(LTRIM(RTRIM(COALESCE(m.alt_text,''))))>0", "LENGTH(BTRIM(COALESCE(m.alt_text,'')))>0", StringComparison.OrdinalIgnoreCase)
            .Replace("show_cgpa=1", "show_cgpa=TRUE", StringComparison.Ordinal)
            .Replace("show_cgpa_updated_date=1", "show_cgpa_updated_date=TRUE", StringComparison.Ordinal)
            .Replace(" visible=1", " visible=TRUE", StringComparison.Ordinal)
            .Replace("enabled=1", "enabled=TRUE", StringComparison.Ordinal)
            .Replace("enabled=0", "enabled=FALSE", StringComparison.Ordinal)
            .Replace("email_visible=1", "email_visible=TRUE", StringComparison.Ordinal)
            .Replace("phone_visible=1", "phone_visible=TRUE", StringComparison.Ordinal)
            .Replace("whatsapp_visible=1", "whatsapp_visible=TRUE", StringComparison.Ordinal)
            .Replace("location_visible=1", "location_visible=TRUE", StringComparison.Ordinal)
            .Replace("portrait_visible=1", "portrait_visible=TRUE", StringComparison.Ordinal)
            .Replace("show_footer=1", "show_footer=TRUE", StringComparison.Ordinal)
            .Replace("show_footer=0", "show_footer=FALSE", StringComparison.Ordinal);

        return adapted;
    }

    public static string RowLockSuffix(DbConnection connection) =>
        connection is NpgsqlConnection ? " FOR UPDATE" : string.Empty;

    public static DbParameter AddParam(DbCommand cmd, string name, DbType type, object? value, int? size = null)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;

        if (cmd is NpgsqlCommand && type == DbType.Byte)
        {
            p.DbType = DbType.Int16;
            p.Value = value is null or DBNull ? DBNull.Value : Convert.ToInt16(value);
        }
        else
        {
            p.DbType = type;
            p.Value = value ?? DBNull.Value;
        }

        if (size.HasValue && size.Value > 0 && type == DbType.String)
        {
            p.Size = size.Value;
        }

        cmd.Parameters.Add(p);
        return p;
    }

    public static object? NormalizeJsonValue(object? value) => value switch
    {
        null or DBNull => null,
        DateOnly d => d.ToString("yyyy-MM-dd"),
        DateTime dt => dt,
        _ => value
    };

    public ValueTask DisposeAsync() =>
        _postgresDataSource is not null ? _postgresDataSource.DisposeAsync() : ValueTask.CompletedTask;
}
