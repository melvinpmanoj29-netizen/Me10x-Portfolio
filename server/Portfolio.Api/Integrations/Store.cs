using System.Data.Common;
using Portfolio.Api.Data;

namespace Portfolio.Api.Integrations;

internal static class Store
{
    public static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    public static DbCommand Sql(DbConnection db, DbTransaction? tx, string sql, params (string Key, object? Value)[] values)
    {
        var command = PortfolioDatabase.CreateCommand(db, sql, tx);
        foreach (var (key, value) in values)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@" + key;
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }
        return command;
    }

    public static async Task<int> Write(DbConnection db, DbTransaction? tx, CancellationToken ct,
        string sql, params (string Key, object? Value)[] values)
    {
        await using var command = Sql(db, tx, sql, values);
        return await command.ExecuteNonQueryAsync(ct);
    }
}
