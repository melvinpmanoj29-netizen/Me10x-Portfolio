using Microsoft.AspNetCore.Identity;
using Portfolio.Api.Data;
using System.Data;
using System.Data.Common;
using System.Security.Cryptography;

namespace Portfolio.Api.Security;

/// <summary>Offline bootstrap operations; never expose these directly as anonymous HTTP endpoints.</summary>
public sealed class AdminBootstrap(MfaSecrets secrets)
{
    private sealed record Account(string Hash, bool Enabled, bool Confirmed, byte[]? Secret, long? LastCounter);
    private static async Task<Account?> LockAccount(DbConnection db, DbTransaction tx, Guid id, CancellationToken ct)
    {
        await using var command = PortfolioDatabase.CreateCommand(db, "SELECT password_hash,enabled,mfa_confirmed,mfa_secret_protected,mfa_last_counter FROM dbo.admin_users WITH (UPDLOCK,HOLDLOCK) WHERE id=@id" + PortfolioDatabase.RowLockSuffix(db), tx);
        PortfolioDatabase.AddParam(command, "@id", DbType.Guid, id);
        await using var reader = await command.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? new Account(reader.GetString(0), reader.GetBoolean(1), reader.GetBoolean(2), reader.IsDBNull(3) ? null : (byte[])reader[3], reader.IsDBNull(4) ? null : reader.GetInt64(4)) : null;
    }
    private static bool PasswordMatches(Guid id, string password, string hash) => new PasswordHasher<string>().VerifyHashedPassword(id.ToString(), hash, password) != PasswordVerificationResult.Failed;
    private long? Verify(Guid id, byte[] encrypted, string? code, long? previous, DateTimeOffset now)
    {
        byte[] secret; try { secret = secrets.Unprotect(id, encrypted); } catch (CryptographicException) { return null; }
        try { return Totp.Verify(secret, code, now, previous); } finally { CryptographicOperations.ZeroMemory(secret); }
    }
    public async Task<bool> EnrollAsync(DbConnection db, Guid id, string password, byte[] encrypted, string? code, IReadOnlyList<string> recoveryCodes, DateTimeOffset now, CancellationToken ct)
    {
        if (recoveryCodes.Count != 10 || recoveryCodes.Distinct(StringComparer.Ordinal).Count() != 10 || recoveryCodes.Any(codeValue => RecoveryCodes.Hash(codeValue) is null)) return false;
        await using var tx = await db.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var account = await LockAccount(db, tx, id, ct);
        if (account is null || account.Enabled || account.Confirmed || account.Secret is not null || !PasswordMatches(id, password, account.Hash)) return false;
        var counter = Verify(id, encrypted, code, null, now); if (!counter.HasValue) return false;
        if (!await MfaEnrollment.StorePendingAsync(db, id, encrypted, ct, tx) || !await MfaCounter.ConfirmEnrollmentAsync(db, id, encrypted, counter.Value, ct, tx)) return false;
        foreach (var recovery in recoveryCodes) { await using var command = PortfolioDatabase.CreateCommand(db, "INSERT INTO dbo.admin_recovery_codes(admin_user_id,code_hash) VALUES (@id,@hash)", tx); PortfolioDatabase.AddParam(command, "@id", DbType.Guid, id); PortfolioDatabase.AddParam(command, "@hash", DbType.Binary, RecoveryCodes.Hash(recovery)!); await command.ExecuteNonQueryAsync(ct); }
        await tx.CommitAsync(ct); return true;
    }
    public async Task<bool> ActivateAsync(DbConnection db, Guid id, string password, string? code, DateTimeOffset now, CancellationToken ct)
    {
        await using var tx = await db.BeginTransactionAsync(IsolationLevel.Serializable, ct); var account = await LockAccount(db, tx, id, ct);
        if (account is null || account.Enabled || !account.Confirmed || account.Secret is null || !PasswordMatches(id, password, account.Hash)) return false;
        var counter = Verify(id, account.Secret, code, account.LastCounter, now); if (!counter.HasValue) return false;
        await using (var update = PortfolioDatabase.CreateCommand(db, "UPDATE dbo.admin_users SET mfa_last_counter=@counter WHERE id=@id", tx)) { PortfolioDatabase.AddParam(update, "@id", DbType.Guid, id); PortfolioDatabase.AddParam(update, "@counter", DbType.Int64, counter.Value); await update.ExecuteNonQueryAsync(ct); }
        if (!await AdminActivation.ActivateAsync(db, id, ct, tx)) return false;
        await tx.CommitAsync(ct); return true;
    }
    public async Task<bool> RecoverAsync(DbConnection db, Guid id, string password, string? recoveryCode, CancellationToken ct)
    {
        await using var tx = await db.BeginTransactionAsync(IsolationLevel.Serializable, ct); var account = await LockAccount(db, tx, id, ct);
        if (account is null || !account.Enabled || !account.Confirmed || !PasswordMatches(id, password, account.Hash) || !await RecoveryCodes.ConsumeAsync(db, id, recoveryCode, ct, tx)) return false;
        await using var resetUser = PortfolioDatabase.CreateCommand(db, "UPDATE dbo.admin_users SET enabled=0,mfa_confirmed=0,mfa_secret_protected=NULL,mfa_last_counter=NULL,failed_attempts=0,locked_until=NULL,session_version=session_version+1 WHERE id=@id", tx);
        PortfolioDatabase.AddParam(resetUser, "@id", DbType.Guid, id); await resetUser.ExecuteNonQueryAsync(ct);
        await using var resetCodes = PortfolioDatabase.CreateCommand(db, "UPDATE dbo.admin_recovery_codes SET used_at=COALESCE(used_at,SYSUTCDATETIME()) WHERE admin_user_id=@id", tx);
        PortfolioDatabase.AddParam(resetCodes, "@id", DbType.Guid, id); await resetCodes.ExecuteNonQueryAsync(ct);
        await tx.CommitAsync(ct); return true;
    }
}
