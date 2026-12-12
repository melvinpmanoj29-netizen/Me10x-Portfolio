using System.Security.Cryptography;
using System.Text;
using System.Data;
using System.Data.Common;
using Portfolio.Api.Data;

namespace Portfolio.Api.Security;

/// <summary>High-entropy single-use codes. The surrounding recovery flow must rate-limit and reverify identity.</summary>
public static class RecoveryCodes
{
    public static string Generate() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    public static byte[]? Hash(string? code)
    {
        if (code is null || code.Length != 32 || code.Any(c => c is not (>= '0' and <= '9') and not (>= 'A' and <= 'F'))) return null;
        return SHA256.HashData(Encoding.ASCII.GetBytes(code));
    }

    public static async Task<bool> ConsumeAsync(DbConnection connection, Guid adminId, string? code, CancellationToken cancellationToken, DbTransaction? transaction = null)
    {
        var hash = Hash(code); if (hash is null) return false;
        await using var command = PortfolioDatabase.CreateCommand(connection, "UPDATE dbo.admin_recovery_codes SET used_at=SYSUTCDATETIME() WHERE admin_user_id=@id AND code_hash=@hash AND used_at IS NULL AND EXISTS (SELECT 1 FROM dbo.admin_users WHERE id=@id AND enabled=1 AND mfa_confirmed=1)", transaction);
        PortfolioDatabase.AddParam(command, "@id", DbType.Guid, adminId);
        PortfolioDatabase.AddParam(command, "@hash", DbType.Binary, hash);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }
}
