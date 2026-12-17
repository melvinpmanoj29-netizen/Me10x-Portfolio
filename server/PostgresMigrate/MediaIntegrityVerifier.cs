using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using Npgsql;

namespace PostgresMigrate;

public sealed record MediaChecksumEntry(Guid Id, long ByteLength, string ContentSha256);

public sealed record MediaMismatch(
    Guid Id,
    long? SourceBytes,
    long? DestinationBytes,
    string? SourceSha256,
    string? DestinationSha256,
    string Reason);

public sealed record MediaComparisonResult(
    int SourceCount,
    int DestinationCount,
    long SourceTotalBytes,
    long DestinationTotalBytes,
    string SourceAggregateSha256,
    string DestinationAggregateSha256,
    IReadOnlyList<MediaMismatch> Mismatches)
{
    public bool Matched =>
        Mismatches.Count == 0 &&
        SourceCount == DestinationCount &&
        SourceTotalBytes == DestinationTotalBytes &&
        string.Equals(SourceAggregateSha256, DestinationAggregateSha256, StringComparison.Ordinal);
}

public static class MediaIntegrityVerifier
{
    public static string NormalizeGuid(Guid id) => id.ToString("D").ToLowerInvariant();

    public static string ComputeMigrationSha256(string sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var normalizedLf = sql.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\r", "\n", StringComparison.Ordinal);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalizedLf)));
    }

    public static MediaChecksumEntry ComputeEntry(Guid id, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var sha256 = Convert.ToHexString(SHA256.HashData(content));
        return new MediaChecksumEntry(id, content.LongLength, sha256);
    }

    public static string ComputeAggregateSha256(IEnumerable<MediaChecksumEntry> entries)
    {
        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var entry in entries.OrderBy(e => NormalizeGuid(e.Id), StringComparer.Ordinal))
        {
            var line = $"{NormalizeGuid(entry.Id)}:{entry.ByteLength.ToString(CultureInfo.InvariantCulture)}:{entry.ContentSha256}\n";
            hasher.AppendData(Encoding.UTF8.GetBytes(line));
        }
        return Convert.ToHexString(hasher.GetHashAndReset());
    }

    public static async Task<IReadOnlyList<MediaChecksumEntry>> ReadSqlServerAsync(SqlConnection db)
    {
        await using var cmd = new SqlCommand("SELECT id, content FROM dbo.media_assets", db);
        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SequentialAccess);
        var entries = new List<MediaChecksumEntry>();
        while (await reader.ReadAsync())
        {
            var id = reader.GetGuid(0);
            var bytes = await reader.GetFieldValueAsync<byte[]>(1);
            entries.Add(ComputeEntry(id, bytes));
        }
        return entries;
    }

    public static async Task<IReadOnlyList<MediaChecksumEntry>> ReadPostgresAsync(NpgsqlConnection db, NpgsqlTransaction? tx = null)
    {
        await using var cmd = new NpgsqlCommand("SELECT id, content FROM public.media_assets", db, tx);
        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SequentialAccess);
        var entries = new List<MediaChecksumEntry>();
        while (await reader.ReadAsync())
        {
            var id = reader.GetGuid(0);
            var bytes = await reader.GetFieldValueAsync<byte[]>(1);
            entries.Add(ComputeEntry(id, bytes));
        }
        return entries;
    }

    public static MediaComparisonResult Compare(
        IReadOnlyList<MediaChecksumEntry> source,
        IReadOnlyList<MediaChecksumEntry> destination)
    {
        var mismatches = new List<MediaMismatch>();
        var srcMap = new Dictionary<Guid, MediaChecksumEntry>();
        foreach (var item in source)
        {
            if (!srcMap.TryAdd(item.Id, item))
            {
                mismatches.Add(new MediaMismatch(item.Id, item.ByteLength, null, item.ContentSha256, null, "Duplicate media ID in source"));
            }
        }

        var dstMap = new Dictionary<Guid, MediaChecksumEntry>();
        foreach (var item in destination)
        {
            if (!dstMap.TryAdd(item.Id, item))
            {
                mismatches.Add(new MediaMismatch(item.Id, null, item.ByteLength, null, item.ContentSha256, "Duplicate media ID in destination"));
            }
        }

        var allIds = srcMap.Keys.Union(dstMap.Keys).OrderBy(NormalizeGuid, StringComparer.Ordinal);
        foreach (var id in allIds)
        {
            var hasSrc = srcMap.TryGetValue(id, out var srcEntry);
            var hasDst = dstMap.TryGetValue(id, out var dstEntry);

            if (!hasDst && srcEntry is not null)
            {
                mismatches.Add(new MediaMismatch(id, srcEntry.ByteLength, null, srcEntry.ContentSha256, null, "Missing in destination"));
                continue;
            }
            if (!hasSrc && dstEntry is not null)
            {
                mismatches.Add(new MediaMismatch(id, null, dstEntry.ByteLength, null, dstEntry.ContentSha256, "Unexpected extra record in destination"));
                continue;
            }
            if (srcEntry is not null && dstEntry is not null)
            {
                if (srcEntry.ByteLength != dstEntry.ByteLength ||
                    !string.Equals(srcEntry.ContentSha256, dstEntry.ContentSha256, StringComparison.Ordinal))
                {
                    var reason = srcEntry.ByteLength != dstEntry.ByteLength
                        ? "Byte length mismatch"
                        : "SHA-256 content mismatch";
                    mismatches.Add(new MediaMismatch(
                        id,
                        srcEntry.ByteLength,
                        dstEntry.ByteLength,
                        srcEntry.ContentSha256,
                        dstEntry.ContentSha256,
                        reason));
                }
            }
        }

        var srcTotalBytes = source.Sum(e => e.ByteLength);
        var dstTotalBytes = destination.Sum(e => e.ByteLength);
        var srcAgg = ComputeAggregateSha256(source);
        var dstAgg = ComputeAggregateSha256(destination);

        if (mismatches.Count == 0 && !string.Equals(srcAgg, dstAgg, StringComparison.Ordinal))
        {
            mismatches.Add(new MediaMismatch(Guid.Empty, srcTotalBytes, dstTotalBytes, srcAgg, dstAgg, "Aggregate SHA-256 mismatch"));
        }

        return new MediaComparisonResult(
            source.Count,
            destination.Count,
            srcTotalBytes,
            dstTotalBytes,
            srcAgg,
            dstAgg,
            mismatches);
    }

    public static void PrintReport(MediaComparisonResult result)
    {
        Console.WriteLine(
            $"Media verification: count={result.DestinationCount}/{result.SourceCount}, " +
            $"bytes={result.DestinationTotalBytes}/{result.SourceTotalBytes}, " +
            $"sha256={(result.Matched ? "MATCH" : "MISMATCH")} " +
            $"(src={result.SourceAggregateSha256[..12]}..., dst={result.DestinationAggregateSha256[..12]}...)");

        if (result.Mismatches.Count == 0) return;

        Console.Error.WriteLine($"Media integrity mismatches detected ({result.Mismatches.Count}):");
        foreach (var m in result.Mismatches)
        {
            Console.Error.WriteLine(
                $"  - ID={NormalizeGuid(m.Id)} | {m.Reason} | " +
                $"srcBytes={m.SourceBytes?.ToString(CultureInfo.InvariantCulture) ?? "missing"}, " +
                $"dstBytes={m.DestinationBytes?.ToString(CultureInfo.InvariantCulture) ?? "missing"} | " +
                $"srcSha256={m.SourceSha256 ?? "missing"}, dstSha256={m.DestinationSha256 ?? "missing"}");
        }
    }

    // Replicates SQL Server's uniqueidentifier sort precedence (byte groups: 10..15, 8..9, 6..7, 4..5, 0..3).
    private static int CompareSqlServerGuidOrder(Guid a, Guid b)
    {
        byte[] sqlOrder = [10, 11, 12, 13, 14, 15, 8, 9, 6, 7, 4, 5, 0, 1, 2, 3];
        var ab = a.ToByteArray();
        var bb = b.ToByteArray();
        foreach (var idx in sqlOrder)
        {
            var cmp = ab[idx].CompareTo(bb[idx]);
            if (cmp != 0) return cmp;
        }
        return 0;
    }

    public static void RunRegressionTests()
    {
        // Construct fixtures whose SQL Server uniqueidentifier sort order differs from PostgreSQL RFC 4122 UUID order.
        var samples = new (Guid Id, byte[] Data)[]
        {
            (Guid.Parse("ffffffff-0000-0000-0000-000000000001"), Encoding.UTF8.GetBytes("png-header-and-payload-1")),
            (Guid.Parse("00000001-0000-0000-0000-00000000ffff"), Encoding.UTF8.GetBytes("jpeg-payload-2")),
            (Guid.Parse("7a2f1900-1234-4bcd-8000-000000000010"), Encoding.UTF8.GetBytes("pdf-payload-3")),
            (Guid.Parse("11111111-2222-3333-4444-555555555555"), new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 0, 1 }),
            (Guid.Parse("99999999-aaaa-bbbb-cccc-000000000002"), new byte[] { 37, 80, 68, 70, 45, 49, 46, 52 }),
        };

        var sqlSorted = samples
            .OrderBy(x => x.Id, Comparer<Guid>.Create(CompareSqlServerGuidOrder))
            .Select(x => ComputeEntry(x.Id, x.Data))
            .ToArray();

        var pgSorted = samples
            .OrderBy(x => NormalizeGuid(x.Id), StringComparer.Ordinal)
            .Select(x => ComputeEntry(x.Id, x.Data))
            .ToArray();

        if (sqlSorted.Select(x => x.Id).SequenceEqual(pgSorted.Select(x => x.Id)))
        {
            throw new Exception("Test fixture did not exercise diverging SQL Server vs PostgreSQL UUID sort order.");
        }

        // 1. Different row order & SQL Server vs Postgres UUID order must match cleanly.
        var orderTest = Compare(sqlSorted, pgSorted);
        if (!orderTest.Matched || orderTest.SourceCount != 5 || orderTest.DestinationCount != 5)
        {
            throw new Exception("Regression test failed: diverging DB row/UUID orders should still verify as matching.");
        }

        var reversedTest = Compare(sqlSorted, pgSorted.Reverse().ToArray());
        if (!reversedTest.Matched)
        {
            throw new Exception("Regression test failed: arbitrary row order should still verify as matching.");
        }

        // 2. Genuine 1-bit binary corruption with identical row count and identical byte length MUST fail.
        var corruptedBytes = (byte[])samples[2].Data.Clone();
        corruptedBytes[0] ^= 0x01;
        var corruptedDest = pgSorted
            .Select(e => e.Id == samples[2].Id ? ComputeEntry(e.Id, corruptedBytes) : e)
            .ToArray();

        var corruptionTest = Compare(sqlSorted, corruptedDest);
        if (corruptionTest.Matched || corruptionTest.SourceTotalBytes != corruptionTest.DestinationTotalBytes)
        {
            throw new Exception("Regression test failed: 1-bit corruption with equal byte length was not rejected.");
        }
        if (corruptionTest.Mismatches.Count != 1 || corruptionTest.Mismatches[0].Id != samples[2].Id)
        {
            throw new Exception("Regression test failed: corrupted media ID was not pinpointed accurately.");
        }

        // 3. Missing destination record MUST fail with exact missing ID.
        var missingDest = pgSorted.Where(e => e.Id != samples[0].Id).ToArray();
        var missingTest = Compare(sqlSorted, missingDest);
        if (missingTest.Matched || missingTest.Mismatches.Count != 1 || missingTest.Mismatches[0].Id != samples[0].Id)
        {
            throw new Exception("Regression test failed: missing destination media record was not pinpointed.");
        }

        // 4. Truncated payload MUST fail with exact byte lengths reported.
        var truncatedDest = pgSorted
            .Select(e => e.Id == samples[4].Id ? ComputeEntry(e.Id, samples[4].Data[..^1]) : e)
            .ToArray();
        var lengthTest = Compare(sqlSorted, truncatedDest);
        if (lengthTest.Matched || lengthTest.Mismatches.Count != 1 || lengthTest.Mismatches[0].DestinationBytes != samples[4].Data.LongLength - 1)
        {
            throw new Exception("Regression test failed: byte length mismatch was not reported accurately.");
        }

        // 5. Migration checksum normalization must match LF and CRLF line endings while rejecting content changes.
        var lfMigrationHash = ComputeMigrationSha256("CREATE TABLE t(id int);\n");
        var crlfMigrationHash = ComputeMigrationSha256("CREATE TABLE t(id int);\r\n");
        var editedMigrationHash = ComputeMigrationSha256("CREATE TABLE t(id bigint);\n");
        if (!string.Equals(lfMigrationHash, crlfMigrationHash, StringComparison.Ordinal) ||
            string.Equals(lfMigrationHash, editedMigrationHash, StringComparison.Ordinal))
        {
            throw new Exception("Regression test failed: migration checksum normalization check failed.");
        }

        Console.WriteLine("MediaIntegrityVerifier regression tests passed (row order, SQL Server vs Postgres UUID sort precedence, 1-bit binary corruption, missing record, byte length mismatch, migration LF checksum).");
    }
}
