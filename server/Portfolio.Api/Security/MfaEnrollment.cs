using System.Security.Cryptography;
using System.Data;
using System.Data.Common;
using Portfolio.Api.Data;

namespace Portfolio.Api.Security;

/// <summary>Enrollment primitives only. Activation must atomically persist the protected secret and counter.</summary>
public sealed class MfaEnrollment(MfaSecrets secrets)
{
    public (byte[] Secret, byte[] ProtectedSecret) Begin(Guid adminId)
    {
        var secret = secrets.Generate();
        return (secret, secrets.Protect(adminId, secret));
    }

    public long? Confirm(Guid adminId, byte[] protectedSecret, string? code, DateTimeOffset now)
    {
        byte[] secret;
        try { secret = secrets.Unprotect(adminId, protectedSecret); }
        catch (CryptographicException) { return null; }
        try { return Totp.Verify(secret, code, now, null); }
        finally { CryptographicOperations.ZeroMemory(secret); }
    }

    /// <summary>Stores a pending secret only for a disabled account that has not confirmed MFA.</summary>
    public static async Task<bool> StorePendingAsync(DbConnection connection, Guid adminId, byte[] protectedSecret, CancellationToken cancellationToken, DbTransaction? transaction = null)
    {
        if (protectedSecret.Length == 0) return false;
        await using var command = PortfolioDatabase.CreateCommand(connection, "UPDATE dbo.admin_users SET mfa_secret_protected=@secret,mfa_last_counter=NULL WHERE id=@id AND enabled=0 AND mfa_confirmed=0 AND mfa_secret_protected IS NULL", transaction);
        PortfolioDatabase.AddParam(command, "@id", DbType.Guid, adminId);
        PortfolioDatabase.AddParam(command, "@secret", DbType.Binary, protectedSecret);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }
}
