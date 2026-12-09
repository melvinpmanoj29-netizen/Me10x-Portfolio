using Microsoft.AspNetCore.DataProtection;
using System.Security.Cryptography;

namespace Portfolio.Api.Security;

/// <summary>Protects a TOTP secret for one administrator. Persist the Data Protection key ring securely.</summary>
public sealed class MfaSecrets(IDataProtectionProvider provider)
{
    private IDataProtector Protector(Guid administratorId) => provider.CreateProtector("ME10X.MFA.TOTP.v1", administratorId.ToString("D"));

    public byte[] Generate() => RandomNumberGenerator.GetBytes(20);

    public byte[] Protect(Guid administratorId, byte[] secret)
    {
        if (secret.Length != 20) throw new ArgumentException("A 20-byte secret is required.", nameof(secret));
        return Protector(administratorId).Protect(secret);
    }

    public byte[] Unprotect(Guid administratorId, byte[] protectedSecret)
    {
        var secret = Protector(administratorId).Unprotect(protectedSecret);
        if (secret.Length != 20) throw new CryptographicException("Invalid protected MFA secret.");
        return secret;
    }
}
