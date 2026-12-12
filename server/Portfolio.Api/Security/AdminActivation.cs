using System.Data;
using System.Data.Common;
using Portfolio.Api.Data;

namespace Portfolio.Api.Security;

/// <summary>Activation primitive for a trusted provisioning workflow. Not exposed as a public endpoint.</summary>
public static class AdminActivation
{
    public static async Task<bool> ActivateAsync(DbConnection connection, Guid adminId, CancellationToken cancellationToken, DbTransaction? transaction = null)
    {
        await using var command = PortfolioDatabase.CreateCommand(connection, "UPDATE dbo.admin_users SET enabled=1,session_version=session_version+1 WHERE id=@id AND enabled=0 AND mfa_confirmed=1 AND mfa_secret_protected IS NOT NULL AND mfa_last_counter IS NOT NULL AND (SELECT COUNT(*) FROM dbo.admin_recovery_codes WHERE admin_user_id=@id AND used_at IS NULL)>=8", transaction);
        PortfolioDatabase.AddParam(command, "@id", DbType.Guid, adminId);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }
}
