using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Portfolio.Api.Security;

/// <summary>RFC 6238 six-digit SHA-1 TOTP. The caller must persist the accepted counter atomically to prevent replay.</summary>
public static class Totp
{
    public static long? Verify(ReadOnlySpan<byte> secret, string? code, DateTimeOffset now, long? lastAcceptedCounter)
    {
        if (secret.Length < 20 || code is null || code.Length != 6 || code.Any(c => c is < '0' or > '9')) return null;
        var current = now.ToUnixTimeSeconds() / 30;
        if (current < 0) return null;
        var supplied = System.Text.Encoding.ASCII.GetBytes(code);
        long? accepted = null;
        Span<byte> input = stackalloc byte[8];
        for (var delta = -1; delta <= 1; delta++)
        {
            var counter = current + delta;
            if (counter < 0) continue;
            BinaryPrimitives.WriteInt64BigEndian(input, counter);
            var digest = HMACSHA1.HashData(secret, input);
            var offset = digest[^1] & 0x0f;
            var value = (BinaryPrimitives.ReadInt32BigEndian(digest.AsSpan(offset, 4)) & int.MaxValue) % 1_000_000;
            var expected = System.Text.Encoding.ASCII.GetBytes(value.ToString("D6", System.Globalization.CultureInfo.InvariantCulture));
            if (CryptographicOperations.FixedTimeEquals(supplied, expected) && (!lastAcceptedCounter.HasValue || counter > lastAcceptedCounter.Value)) accepted = counter;
        }
        return accepted;
    }
}
