using Microsoft.Data.SqlClient;
using System.Data;

namespace Portfolio.Api.Security;

/// <summary>Activation primitive for a trusted provisioning workflow. Not exposed as a public endpoint.</summary>
public static class AdminActivation
{
    public static async Task<bool> ActivateAsync(SqlConnection connection, Guid adminId, CancellationToken cancellationToken, SqlTransaction? transaction = null)
    {
        await using var command = new SqlCommand("UPDATE dbo.admin_users SET enabled=1,session_version=session_version+1 WHERE id=@id AND enabled=0 AND mfa_confirmed=1 AND mfa_secret_protected IS NOT NULL AND mfa_last_counter IS NOT NULL AND (SELECT COUNT(*) FROM dbo.admin_recovery_codes WHERE admin_user_id=@id AND used_at IS NULL)>=8", connection, transaction);
        command.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = adminId;
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }
}
