using Microsoft.Data.SqlClient;
using System.Data;

namespace Portfolio.Api.Security;

public static class MfaCounter
{
    /// <summary>Confirms a pending secret only if it has not been replaced and the account is still disabled.</summary>
    public static async Task<bool> ConfirmEnrollmentAsync(SqlConnection connection, Guid adminId, byte[] protectedSecret, long counter, CancellationToken cancellationToken, SqlTransaction? transaction = null)
    {
        await using var command = new SqlCommand("UPDATE dbo.admin_users SET mfa_confirmed=1,mfa_last_counter=@counter WHERE id=@id AND enabled=0 AND mfa_confirmed=0 AND mfa_secret_protected=@secret", connection, transaction);
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = adminId;
        command.Parameters.Add("@counter", SqlDbType.BigInt).Value = counter;
        command.Parameters.Add("@secret", SqlDbType.VarBinary, -1).Value = protectedSecret;
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }
    /// <summary>Consumes a verified counter atomically. Concurrent requests cannot reuse the same code.</summary>
    public static async Task<bool> ConsumeAsync(SqlConnection connection, Guid adminId, long counter, CancellationToken cancellationToken)
    {
        await using var command = new SqlCommand("UPDATE dbo.admin_users SET mfa_last_counter=@counter WHERE id=@id AND enabled=1 AND mfa_confirmed=1 AND (mfa_last_counter IS NULL OR mfa_last_counter < @counter)", connection);
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = adminId;
        command.Parameters.Add("@counter", SqlDbType.BigInt).Value = counter;
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }
}
