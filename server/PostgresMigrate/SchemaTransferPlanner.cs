using System.Data;
using Microsoft.Data.SqlClient;
using Npgsql;

namespace PostgresMigrate;

internal sealed record TableSpec(string Name, string[] Columns, DbType[] Types, string KeyColumn);

internal sealed record MfaSchemaState(
    bool HasRecoveryTable,
    bool HasSecretColumn,
    bool HasConfirmedColumn,
    bool HasLastCounterColumn,
    long RecoveryCodeCount = 0,
    long PopulatedMfaUserCount = 0)
{
    public bool HasAllLegacyColumns => HasSecretColumn && HasConfirmedColumn && HasLastCounterColumn;
    public bool HasAnyLegacyObjects => HasRecoveryTable || HasSecretColumn || HasConfirmedColumn || HasLastCounterColumn;
}

internal static class SchemaTransferPlanner
{
    public static TableSpec[] BaseTables { get; } =
    [
        new("media_assets", ["id", "original_name", "mime_type", "alt_text", "content", "status", "created_at"],
            [DbType.Guid, DbType.String, DbType.String, DbType.String, DbType.Binary, DbType.String, DbType.DateTimeOffset], "id"),
        new("skill_categories", ["id", "name", "description", "display_order", "status"],
            [DbType.Guid, DbType.String, DbType.String, DbType.Int32, DbType.String], "id"),
        new("public_profile", ["id", "full_name", "brand_name", "headline", "tagline", "bio", "availability", "status", "portrait_media_id", "portrait_alt", "portrait_visible", "portrait_position_x", "portrait_position_y", "portrait_layout", "resume_media_id"],
            [DbType.Int32, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.Guid, DbType.String, DbType.Boolean, DbType.Int16, DbType.Int16, DbType.String, DbType.Guid], "id"),
        new("site_sections", ["section_key", "title", "description", "enabled", "display_order"],
            [DbType.String, DbType.String, DbType.String, DbType.Boolean, DbType.Int32], "section_key"),
        new("skills", ["id", "name", "description", "is_learning", "status", "display_order", "category_id", "media_id"],
            [DbType.Guid, DbType.String, DbType.String, DbType.Boolean, DbType.String, DbType.Int32, DbType.Guid, DbType.Guid], "id"),
        new("achievements", ["id", "title", "description", "status", "display_order", "media_id", "issuer", "kind", "earned_date", "expiration_date", "credential_id", "verification_url", "detail", "outcomes", "associated_skills", "pdf_id", "featured"],
            [DbType.Guid, DbType.String, DbType.String, DbType.String, DbType.Int32, DbType.Guid, DbType.String, DbType.String, DbType.Date, DbType.Date, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.Guid, DbType.Boolean], "id"),
        new("experiences", ["id", "title", "organisation", "description", "status", "display_order"],
            [DbType.Guid, DbType.String, DbType.String, DbType.String, DbType.String, DbType.Int32], "id"),
        new("education", ["id", "qualification", "institution", "description", "status", "display_order"],
            [DbType.Guid, DbType.String, DbType.String, DbType.String, DbType.String, DbType.Int32], "id"),
        new("services", ["id", "title", "description", "status", "display_order", "media_id"],
            [DbType.Guid, DbType.String, DbType.String, DbType.Int32, DbType.Guid], "id"),
        new("projects", ["id", "title", "slug", "short_description", "overview", "problem_statement", "solution", "contributions", "architecture", "challenges", "lessons_learned", "project_type", "project_state", "repository_url", "live_demo_url", "status", "featured", "display_order", "deleted_at", "seo_title", "seo_description", "cover_id"],
            [DbType.Guid, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.Boolean, DbType.Int32, DbType.DateTimeOffset, DbType.String, DbType.String, DbType.Guid], "id"),
        new("project_features", ["id", "project_id", "content", "display_order"],
            [DbType.Guid, DbType.Guid, DbType.String, DbType.Int32], "id"),
        new("project_technologies", ["project_id", "name"],
            [DbType.Guid, DbType.String], "project_id"),
        new("project_media", ["project_id", "media_id", "display_order"],
            [DbType.Guid, DbType.Guid, DbType.Int32], "project_id"),
        new("contact_settings", ["id", "heading", "description", "email", "email_visible", "phone", "phone_visible", "whatsapp", "whatsapp_visible", "location", "location_visible", "availability"],
            [DbType.Guid, DbType.String, DbType.String, DbType.String, DbType.Boolean, DbType.String, DbType.Boolean, DbType.String, DbType.Boolean, DbType.String, DbType.Boolean, DbType.String], "id"),
        new("contact_messages", ["id", "name", "email", "service", "description", "budget", "deadline", "created_at", "status", "notes"],
            [DbType.Guid, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.Date, DbType.DateTimeOffset, DbType.String, DbType.String], "id"),
        new("contact_challenges", ["id", "created_at"],
            [DbType.Guid, DbType.DateTimeOffset], "id"),
        new("social_links", ["id", "platform", "label", "url", "username", "icon", "display_order", "status", "show_footer"],
            [DbType.Guid, DbType.String, DbType.String, DbType.String, DbType.String, DbType.String, DbType.Int32, DbType.String, DbType.Boolean], "id"),
    ];

    public static TableSpec CoreAdminUsersTable { get; } = new(
        "admin_users",
        ["id", "email", "password_hash", "enabled", "session_version", "failed_attempts", "locked_until"],
        [DbType.Guid, DbType.String, DbType.String, DbType.Boolean, DbType.Int32, DbType.Int32, DbType.DateTimeOffset],
        "id");

    public static TableSpec LegacyAdminUsersTable { get; } = new(
        "admin_users",
        [.. CoreAdminUsersTable.Columns, "mfa_secret_protected", "mfa_confirmed", "mfa_last_counter"],
        [.. CoreAdminUsersTable.Types, DbType.Binary, DbType.Boolean, DbType.Int64],
        "id");

    public static TableSpec LegacyRecoveryCodesTable { get; } = new(
        "admin_recovery_codes",
        ["id", "admin_user_id", "code_hash", "used_at", "created_at"],
        [DbType.Guid, DbType.Guid, DbType.Binary, DbType.DateTimeOffset, DbType.DateTimeOffset],
        "id");

    public static TableSpec[] BuildEffectiveTables(MfaSchemaState source, MfaSchemaState destination)
    {
        if (!destination.HasAllLegacyColumns && source.PopulatedMfaUserCount > 0)
        {
            throw new InvalidOperationException(
                $"Source admin_users contains {source.PopulatedMfaUserCount} row(s) with populated legacy MFA state, but destination schema has removed legacy MFA columns. Refusing transfer to prevent silent data loss.");
        }

        if (!destination.HasRecoveryTable && source.RecoveryCodeCount > 0)
        {
            throw new InvalidOperationException(
                $"Source admin_recovery_codes contains {source.RecoveryCodeCount} row(s), but destination schema has removed admin_recovery_codes. Refusing transfer to prevent silent data loss.");
        }

        var result = new List<TableSpec>(BaseTables.Length + 2);
        result.AddRange(BaseTables);
        result.Add(source.HasAllLegacyColumns && destination.HasAllLegacyColumns
            ? LegacyAdminUsersTable
            : CoreAdminUsersTable);

        if (source.HasRecoveryTable && destination.HasRecoveryTable)
        {
            result.Add(LegacyRecoveryCodesTable);
        }

        return [.. result];
    }

    public static async Task<TableSpec[]> ResolveTablesAsync(SqlConnection sqlDb, NpgsqlConnection pgDb)
    {
        var source = await ReadSqlServerMfaStateAsync(sqlDb);
        var destination = await ReadPostgresMfaStateAsync(pgDb, tx: null);
        return BuildEffectiveTables(source, destination);
    }

    public static async Task<MfaSchemaState> ReadSqlServerMfaStateAsync(SqlConnection sqlDb)
    {
        static async Task<bool> ColExistsAsync(SqlConnection db, string col)
        {
            await using var cmd = new SqlCommand("SELECT CASE WHEN COL_LENGTH('dbo.admin_users', @col) IS NULL THEN 0 ELSE 1 END", db);
            cmd.Parameters.AddWithValue("@col", col);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 1;
        }

        await using var recExistsCmd = new SqlCommand("SELECT CASE WHEN OBJECT_ID('dbo.admin_recovery_codes', 'U') IS NULL THEN 0 ELSE 1 END", sqlDb);
        var hasRecovery = Convert.ToInt32(await recExistsCmd.ExecuteScalarAsync()) == 1;
        var hasSecret = await ColExistsAsync(sqlDb, "mfa_secret_protected");
        var hasConfirmed = await ColExistsAsync(sqlDb, "mfa_confirmed");
        var hasCounter = await ColExistsAsync(sqlDb, "mfa_last_counter");

        long recoveryRows = 0;
        if (hasRecovery)
        {
            await using var recCountCmd = new SqlCommand("SELECT COUNT(*) FROM dbo.admin_recovery_codes", sqlDb);
            recoveryRows = Convert.ToInt64(await recCountCmd.ExecuteScalarAsync());
        }

        long populatedMfa = 0;
        var conds = new List<string>();
        if (hasSecret) conds.Add("mfa_secret_protected IS NOT NULL");
        if (hasConfirmed) conds.Add("mfa_confirmed = 1");
        if (hasCounter) conds.Add("mfa_last_counter IS NOT NULL");
        if (conds.Count > 0)
        {
            await using var mfaCountCmd = new SqlCommand($"SELECT COUNT(*) FROM dbo.admin_users WHERE {string.Join(" OR ", conds)}", sqlDb);
            populatedMfa = Convert.ToInt64(await mfaCountCmd.ExecuteScalarAsync());
        }

        return new MfaSchemaState(hasRecovery, hasSecret, hasConfirmed, hasCounter, recoveryRows, populatedMfa);
    }

    public static async Task<MfaSchemaState> ReadPostgresMfaStateAsync(NpgsqlConnection pgDb, NpgsqlTransaction? tx)
    {
        await using var recCmd = new NpgsqlCommand("SELECT to_regclass('public.admin_recovery_codes') IS NOT NULL", pgDb, tx);
        var hasRecovery = Convert.ToBoolean(await recCmd.ExecuteScalarAsync());

        var cols = new HashSet<string>(StringComparer.Ordinal);
        await using (var colCmd = new NpgsqlCommand(
            "SELECT column_name FROM information_schema.columns WHERE table_schema='public' AND table_name='admin_users' AND column_name IN ('mfa_secret_protected','mfa_confirmed','mfa_last_counter')",
            pgDb, tx))
        await using (var r = await colCmd.ExecuteReaderAsync())
        {
            while (await r.ReadAsync()) cols.Add(r.GetString(0));
        }

        var hasSecret = cols.Contains("mfa_secret_protected");
        var hasConfirmed = cols.Contains("mfa_confirmed");
        var hasCounter = cols.Contains("mfa_last_counter");

        long recoveryRows = 0;
        if (hasRecovery)
        {
            await using var recCountCmd = new NpgsqlCommand("SELECT COUNT(*) FROM public.admin_recovery_codes", pgDb, tx);
            recoveryRows = Convert.ToInt64(await recCountCmd.ExecuteScalarAsync());
        }

        long populatedMfa = 0;
        var conds = new List<string>();
        if (hasSecret) conds.Add("mfa_secret_protected IS NOT NULL");
        if (hasConfirmed) conds.Add("mfa_confirmed = TRUE");
        if (hasCounter) conds.Add("mfa_last_counter IS NOT NULL");
        if (conds.Count > 0)
        {
            await using var mfaCountCmd = new NpgsqlCommand($"SELECT COUNT(*) FROM public.admin_users WHERE {string.Join(" OR ", conds)}", pgDb, tx);
            populatedMfa = Convert.ToInt64(await mfaCountCmd.ExecuteScalarAsync());
        }

        return new MfaSchemaState(hasRecovery, hasSecret, hasConfirmed, hasCounter, recoveryRows, populatedMfa);
    }

    public static void RunRegressionTests()
    {
        var clean = new MfaSchemaState(false, false, false, false);
        var emptyLegacy = new MfaSchemaState(true, true, true, true, 0, 0);
        var populatedLegacy = new MfaSchemaState(true, true, true, true, 2, 1);

        // 1. Cleaned source -> cleaned dest omits admin_recovery_codes and uses 7 core columns on admin_users
        var cleanPlan = BuildEffectiveTables(clean, clean);
        if (cleanPlan.Any(t => t.Name == "admin_recovery_codes") ||
            cleanPlan.Single(t => t.Name == "admin_users").Columns.Length != 7)
        {
            throw new Exception("Regression test failed: cleaned schema plan retained legacy MFA columns or recovery table.");
        }

        // 2. Empty legacy source -> cleaned dest safely transfers core admin columns without recovery table
        var legacyToCleanPlan = BuildEffectiveTables(emptyLegacy, clean);
        if (legacyToCleanPlan.Any(t => t.Name == "admin_recovery_codes") ||
            legacyToCleanPlan.Single(t => t.Name == "admin_users").Columns.Length != 7)
        {
            throw new Exception("Regression test failed: empty legacy-to-clean plan did not resolve to cleaned schema.");
        }

        // 3. Populated legacy source -> cleaned dest MUST fail safely
        var blocked = false;
        try
        {
            BuildEffectiveTables(populatedLegacy, clean);
        }
        catch (InvalidOperationException)
        {
            blocked = true;
        }
        if (!blocked)
        {
            throw new Exception("Regression test failed: populated legacy MFA source was allowed against cleaned destination.");
        }

        // 4. Legacy source -> legacy dest retains all 10 columns and admin_recovery_codes
        var legacyPlan = BuildEffectiveTables(emptyLegacy, emptyLegacy);
        if (legacyPlan.All(t => t.Name != "admin_recovery_codes") ||
            legacyPlan.Single(t => t.Name == "admin_users").Columns.Length != 10)
        {
            throw new Exception("Regression test failed: legacy-to-legacy compatibility plan altered legacy columns.");
        }

        // 5. Verify NeonAuditRunner distinguishes legacy production (pre-006) from cleaned migration-test (post-006)
        var (prodStatus, prodMsg) = NeonAuditRunner.EvaluateBranchMfaState("production", applied006: false, emptyLegacy);
        if (prodStatus != "PASS" || !prodMsg.Contains("pre-006", StringComparison.Ordinal))
            throw new Exception($"Regression test failed: unexpected production pre-006 audit status {prodStatus}: {prodMsg}");

        var (prodWarnStatus, _) = NeonAuditRunner.EvaluateBranchMfaState("production", applied006: false, populatedLegacy);
        if (prodWarnStatus != "WARN")
            throw new Exception($"Regression test failed: populated legacy MFA on pre-006 production did not warn ({prodWarnStatus}).");

        var (testCleanStatus, _) = NeonAuditRunner.EvaluateBranchMfaState("migration-test", applied006: true, clean);
        if (testCleanStatus != "PASS")
            throw new Exception($"Regression test failed: cleaned post-006 migration-test did not pass ({testCleanStatus}).");

        var (testResidueStatus, _) = NeonAuditRunner.EvaluateBranchMfaState("migration-test", applied006: true, emptyLegacy);
        if (testResidueStatus != "FAIL")
            throw new Exception($"Regression test failed: leftover MFA residue after 006 did not fail ({testResidueStatus}).");

        // 6. Verify 006_cleanup_legacy_mfa.sql LF encoding on disk when migrations directory is reachable
        var m006 = Path.Combine(Directory.GetCurrentDirectory(), "server", "migrations-postgres", "006_cleanup_legacy_mfa.sql");
        if (File.Exists(m006))
        {
            var raw006 = File.ReadAllText(m006);
            if (raw006.Contains('\r'))
                throw new Exception("Regression test failed: 006_cleanup_legacy_mfa.sql contains CRLF instead of LF.");
            var h1 = MediaIntegrityVerifier.ComputeMigrationSha256(raw006);
            if (h1.Length != 64)
                throw new Exception("Regression test failed: invalid SHA-256 checksum length for 006_cleanup_legacy_mfa.sql.");
        }

        // 7. Verify EvaluateLedgerParity across post-006 parity, pre-migration baselines, and broken ledgers
        var diskNames = NeonAuditRunner.ExpectedMigrationNames;
        var diskHashes = diskNames.ToDictionary(n => n, n => new string(n[2], 64), StringComparer.Ordinal);
        var fullLedger = new Dictionary<string, string>(diskHashes, StringComparer.Ordinal);

        var (fullProf, fullFindings) = NeonAuditRunner.EvaluateLedgerParity(diskNames, diskHashes, fullLedger, fullLedger);
        if (fullProf != BranchMigrationProfile.FullPost006 || fullFindings.Any(f => f.Level == "FAIL"))
            throw new Exception("Regression test failed: valid post-006 full parity did not pass cleanly.");

        var preProd002 = diskNames.Take(2).ToDictionary(n => n, n => diskHashes[n], StringComparer.Ordinal);
        var (pre2Prof, pre2Findings) = NeonAuditRunner.EvaluateLedgerParity(diskNames, diskHashes, preProd002, fullLedger);
        if (pre2Prof != BranchMigrationProfile.PreMigrationBaseline || pre2Findings.Any(f => f.Level == "FAIL"))
            throw new Exception("Regression test failed: valid pre-migration (001-002) baseline failed unexpectedly.");

        var preProd003 = diskNames.Take(3).ToDictionary(n => n, n => diskHashes[n], StringComparer.Ordinal);
        var (pre3Prof, pre3Findings) = NeonAuditRunner.EvaluateLedgerParity(diskNames, diskHashes, preProd003, fullLedger);
        if (pre3Prof != BranchMigrationProfile.PreMigrationBaseline || pre3Findings.Any(f => f.Level == "FAIL"))
            throw new Exception("Regression test failed: valid pre-migration (001-003) baseline failed unexpectedly.");

        // Partial 001..005 missing 006 MUST fail
        var missing006Prod = diskNames.Take(5).ToDictionary(n => n, n => diskHashes[n], StringComparer.Ordinal);
        var (missProf, missFindings) = NeonAuditRunner.EvaluateLedgerParity(diskNames, diskHashes, missing006Prod, fullLedger);
        if (missProf != BranchMigrationProfile.Invalid || !missFindings.Any(f => f.Level == "FAIL"))
            throw new Exception("Regression test failed: missing 006 on partial post-004 production was not flagged as FAIL.");

        // Non-contiguous gap (001, 002, 004) MUST fail
        var gapProd = new Dictionary<string, string>(preProd002, StringComparer.Ordinal) { [diskNames[3]] = diskHashes[diskNames[3]] };
        var (_, gapFindings) = NeonAuditRunner.EvaluateLedgerParity(diskNames, diskHashes, gapProd, fullLedger);
        if (!gapFindings.Any(f => f.Level == "FAIL"))
            throw new Exception("Regression test failed: non-contiguous gap on production was not flagged as FAIL.");

        // Corrupted checksum MUST fail
        var badHashProd = new Dictionary<string, string>(fullLedger, StringComparer.Ordinal) { [diskNames[0]] = new string('F', 64) };
        var (_, hashFindings) = NeonAuditRunner.EvaluateLedgerParity(diskNames, diskHashes, badHashProd, fullLedger);
        if (!hashFindings.Any(f => f.Level == "FAIL"))
            throw new Exception("Regression test failed: checksum mismatch on production was not flagged as FAIL.");

        // Extra unexpected migration MUST fail
        var extraProd = new Dictionary<string, string>(fullLedger, StringComparer.Ordinal) { ["007_unexpected.sql"] = new string('A', 64) };
        var (_, extraFindings) = NeonAuditRunner.EvaluateLedgerParity(diskNames, diskHashes, extraProd, fullLedger);
        if (!extraFindings.Any(f => f.Level == "FAIL"))
            throw new Exception("Regression test failed: unexpected ledger entry was not flagged as FAIL.");

        Console.WriteLine("SchemaTransferPlanner & NeonAuditRunner MFA cleanup + parity regression tests passed.");
    }
}
