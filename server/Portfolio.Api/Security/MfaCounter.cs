using System.Data;
using System.Data.Common;
using Portfolio.Api.Data;

namespace Portfolio.Api.Security;

public static class MfaCounter
{
    /// <summary>Confirms a pending secret only if it has not been replaced and the account is still disabled.</summary>
    public static async Task<bool> ConfirmEnrollmentAsync(DbConnection connection, Guid adminId, byte[] protectedSecret, long counter, CancellationToken cancellationToken, DbTransaction? transaction = null)
    {
        await using var command = PortfolioDatabase.CreateCommand(connection, "UPDATE dbo.admin_users SET mfa_confirmed=1,mfa_last_counter=@counter WHERE id=@id AND enabled=0 AND mfa_confirmed=0 AND mfa_secret_protected=@secret", transaction);
        PortfolioDatabase.AddParam(command, "@id", DbType.Guid, adminId);
        PortfolioDatabase.AddParam(command, "@counter", DbType.Int64, counter);
        PortfolioDatabase.AddParam(command, "@secret", DbType.Binary, protectedSecret);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }
    /// <summary>Consumes a verified counter atomically. Concurrent requests cannot reuse the same code.</summary>
    public static async Task<bool> ConsumeAsync(DbConnection connection, Guid adminId, long counter, CancellationToken cancellationToken)
    {
        await using var command = PortfolioDatabase.CreateCommand(connection, "UPDATE dbo.admin_users SET mfa_last_counter=@counter WHERE id=@id AND enabled=1 AND mfa_confirmed=1 AND (mfa_last_counter IS NULL OR mfa_last_counter < @counter)");
        PortfolioDatabase.AddParam(command, "@id", DbType.Guid, adminId);
        PortfolioDatabase.AddParam(command, "@counter", DbType.Int64, counter);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }
}
