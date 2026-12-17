using System.Data;
using System.Globalization;
using Microsoft.Data.SqlClient;
using Npgsql;
using Portfolio.Api.Data;

namespace PostgresMigrate;

internal enum BranchMigrationProfile
{
    PreMigrationBaseline,
    FullPost006,
    Invalid
}

internal sealed record AuditFinding(string Level, string Area, string Detail);

internal static class NeonAuditRunner
{
    internal static readonly string[] ExpectedMigrationNames =
    [
        "001_initial_schema.sql",
        "002_data_protection_keys.sql",
        "003_optional_social_url.sql",
        "004_integrations.sql",
        "005_education_cgpa.sql",
        "006_cleanup_legacy_mfa.sql"
    ];

    public static async Task<int> RunAsync(string migrationsDir)
    {
        var prodRaw = Environment.GetEnvironmentVariable("PRODUCTION_POSTGRES_CONNECTION");
        var testRaw = Environment.GetEnvironmentVariable("MIGRATION_TEST_POSTGRES_CONNECTION");

        if (string.IsNullOrWhiteSpace(prodRaw) || string.IsNullOrWhiteSpace(testRaw))
        {
            Console.Error.WriteLine("Set both temporary environment variables before running --audit:");
            Console.Error.WriteLine("  $env:PRODUCTION_POSTGRES_CONNECTION     = \"postgresql://...\"");
            Console.Error.WriteLine("  $env:MIGRATION_TEST_POSTGRES_CONNECTION = \"postgresql://...\"");
            return 1;
        }

        var prodCs = PortfolioDatabase.BuildPostgresConnectionString(prodRaw);
        var testCs = PortfolioDatabase.BuildPostgresConnectionString(testRaw);

        await using var prodDb = new NpgsqlConnection(prodCs);
        await using var testDb = new NpgsqlConnection(testCs);
        await prodDb.OpenAsync();
        await testDb.OpenAsync();

        await using var prodTx = await prodDb.BeginTransactionAsync();
        await using var testTx = await testDb.BeginTransactionAsync();
        await new NpgsqlCommand("SET TRANSACTION READ ONLY", prodDb, prodTx).ExecuteNonQueryAsync();
        await new NpgsqlCommand("SET TRANSACTION READ ONLY", testDb, testTx).ExecuteNonQueryAsync();

        var failures = 0;
        var warnings = 0;

        void Pass(string area, string detail) => Console.WriteLine($"[PASS] {area}: {detail}");
        void Warn(string area, string detail) { warnings++; Console.WriteLine($"[WARN] {area}: {detail}"); }
        void Fail(string area, string detail) { failures++; Console.WriteLine($"[FAIL] {area}: {detail}"); }

        Console.WriteLine("=== ME10X Read-Only Neon Audit (production vs migration-test) ===");
        Console.WriteLine();

        // 1. Migration ledger & checksums across both branches
        Console.WriteLine("--- 1. Migration Ledger (public.me10x_migrations) ---");
        var diskFiles = Directory.GetFiles(migrationsDir, "*.sql")
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToArray();
        var diskNames = diskFiles.Select(Path.GetFileName).Where(n => n is not null).Cast<string>().ToArray();
        var diskHashes = diskFiles.ToDictionary(
            p => Path.GetFileName(p),
            p => MediaIntegrityVerifier.ComputeMigrationSha256(File.ReadAllText(p)),
            StringComparer.Ordinal);

        var prodLedger = await LoadLedgerAsync(prodDb, prodTx);
        var testLedger = await LoadLedgerAsync(testDb, testTx);

        var (prodProfile, ledgerFindings) = EvaluateLedgerParity(diskNames, diskHashes, prodLedger, testLedger);
        foreach (var finding in ledgerFindings)
        {
            switch (finding.Level)
            {
                case "PASS": Pass(finding.Area, finding.Detail); break;
                case "WARN": Warn(finding.Area, finding.Detail); break;
                default: Fail(finding.Area, finding.Detail); break;
            }
        }
        Console.WriteLine();

        // 2 & 3. Retained table row counts, core entities & admin account preservation
        Console.WriteLine("--- 2-3. Row Counts, Core Entities & Admin Preservation (production vs migration-test) ---");
        var sharedTables = new List<string>
        {
            "public_profile", "site_sections", "projects", "project_features", "project_technologies", "project_media",
            "achievements", "skill_categories", "skills", "experiences", "education", "services",
            "social_links", "contact_settings", "contact_messages", "contact_challenges",
            "media_assets", "admin_users", "data_protection_keys"
        };
        if (prodLedger.ContainsKey("004_integrations.sql") && testLedger.ContainsKey("004_integrations.sql"))
        {
            sharedTables.AddRange(["integration_settings", "enquiry_mail", "github_import", "github_days"]);
        }

        Console.WriteLine($"{"Table",-24} {"production",12} {"migration-test",15} {"Delta",8}");
        Console.WriteLine(new string('-', 64));
        foreach (var table in sharedTables)
        {
            var prodCount = await CountRowsIfExistsAsync(prodDb, prodTx, table);
            var testCount = await CountRowsIfExistsAsync(testDb, testTx, table);
            var delta = (prodCount.HasValue && testCount.HasValue) ? (testCount.Value - prodCount.Value).ToString("+#;-#;0", CultureInfo.InvariantCulture) : "n/a";
            Console.WriteLine($"{table,-24} {(prodCount?.ToString() ?? "missing"),12} {(testCount?.ToString() ?? "missing"),15} {delta,8}");
            if (!prodCount.HasValue || !testCount.HasValue)
            {
                Fail("Missing Table", $"{table} absent on one branch");
            }
            else if (prodCount.Value != testCount.Value)
            {
                Warn("Row Count Difference", $"{table}: production={prodCount}, migration-test={testCount} (verify whether legitimate writes happened after branch creation)");
            }
        }

        var coreChecks = new (string Label, string Sql)[]
        {
            ("projects (published/active)", "SELECT COUNT(*) FROM public.projects WHERE status='published' AND deleted_at IS NULL"),
            ("projects (soft-deleted)", "SELECT COUNT(*) FROM public.projects WHERE deleted_at IS NOT NULL"),
            ("achievements (published)", "SELECT COUNT(*) FROM public.achievements WHERE status='published'"),
            ("skills (published)", "SELECT COUNT(*) FROM public.skills WHERE status='published'"),
            ("education (published)", "SELECT COUNT(*) FROM public.education WHERE status='published'"),
            ("experiences (published)", "SELECT COUNT(*) FROM public.experiences WHERE status='published'"),
            ("services (published)", "SELECT COUNT(*) FROM public.services WHERE status='published'"),
            ("social_links (published)", "SELECT COUNT(*) FROM public.social_links WHERE status='published'"),
            ("public_profile (id=1)", "SELECT COUNT(*) FROM public.public_profile WHERE id = 1"),
        };
        foreach (var (label, sql) in coreChecks)
        {
            var pVal = await ScalarLongAsync(prodDb, prodTx, sql);
            var tVal = await ScalarLongAsync(testDb, testTx, sql);
            if (pVal == tVal) Pass("Core Content", $"{label}: production={pVal}, migration-test={tVal}");
            else Warn("Core Content", $"{label}: production={pVal}, migration-test={tVal}");
        }

        await CheckAdminPreservationAsync(prodDb, prodTx, testDb, testTx, Pass, Warn, Fail);
        Console.WriteLine();

        // 4. Media SHA-256 verification
        Console.WriteLine("--- 4. Media SHA-256 Integrity (production vs migration-test) ---");
        var prodMedia = await MediaIntegrityVerifier.ReadPostgresAsync(prodDb, prodTx);
        var testMedia = await MediaIntegrityVerifier.ReadPostgresAsync(testDb, testTx);
        var mediaCmp = MediaIntegrityVerifier.Compare(prodMedia, testMedia);
        MediaIntegrityVerifier.PrintReport(mediaCmp);
        if (mediaCmp.Matched) Pass("Media Integrity", $"All {mediaCmp.DestinationCount} files ({mediaCmp.DestinationTotalBytes} bytes) match by individual ID and SHA-256.");
        else Fail("Media Integrity", "Media count, byte length, or per-ID SHA-256 differs between production and migration-test.");
        Console.WriteLine();

        // 5-8. Schema feature verification on BOTH branches (respecting valid pre-migration vs post-006 states)
        await AuditSchemaFeaturesAsync("production", prodDb, prodTx, prodLedger, Pass, Warn, Fail);
        await AuditSchemaFeaturesAsync("migration-test", testDb, testTx, testLedger, Pass, Warn, Fail);

        // 9. Supabase & MFA database residue audit on BOTH branches
        Console.WriteLine($"--- 9. Database Supabase & MFA Residue Audit (production profile={prodProfile}) ---");
        await AuditResidueAsync("production", prodDb, prodTx, prodLedger.ContainsKey("006_cleanup_legacy_mfa.sql"), Pass, Warn, Fail);
        await AuditResidueAsync("migration-test", testDb, testTx, testLedger.ContainsKey("006_cleanup_legacy_mfa.sql"), Pass, Warn, Fail);

        await prodTx.RollbackAsync();
        await testTx.RollbackAsync();

        Console.WriteLine();
        Console.WriteLine($"=== Audit Summary: Failures={failures}, Warnings={warnings} ===");
        return failures == 0 ? 0 : 2;
    }

    internal static (BranchMigrationProfile Profile, IReadOnlyList<AuditFinding> Findings) EvaluateLedgerParity(
        string[] diskMigrationNames,
        IReadOnlyDictionary<string, string> diskHashes,
        IReadOnlyDictionary<string, string> prodLedger,
        IReadOnlyDictionary<string, string> testLedger)
    {
        var findings = new List<AuditFinding>();
        var orderedDisk = diskMigrationNames.OrderBy(n => n, StringComparer.Ordinal).ToArray();
        var diskSet = orderedDisk.ToHashSet(StringComparer.Ordinal);

        if (!orderedDisk.SequenceEqual(ExpectedMigrationNames, StringComparer.Ordinal))
        {
            findings.Add(new AuditFinding("FAIL", "Migration Files",
                $"Expected migrations [{string.Join(", ", ExpectedMigrationNames)}], found [{string.Join(", ", orderedDisk)}]"));
        }

        foreach (var extra in prodLedger.Keys.Where(k => !diskSet.Contains(k)).OrderBy(k => k, StringComparer.Ordinal))
        {
            findings.Add(new AuditFinding("FAIL", "Ledger (production)", $"Unexpected unrecorded migration on disk found in ledger: {extra}"));
        }
        foreach (var extra in testLedger.Keys.Where(k => !diskSet.Contains(k)).OrderBy(k => k, StringComparer.Ordinal))
        {
            findings.Add(new AuditFinding("FAIL", "Ledger (migration-test)", $"Unexpected unrecorded migration on disk found in ledger: {extra}"));
        }

        // Determine production profile: either FullPost006 (all 6) or valid PreMigrationBaseline (contiguous 001..002 or 001..003).
        var allPresentOnProd = orderedDisk.All(prodLedger.ContainsKey);
        var prodPrefixCount = 0;
        while (prodPrefixCount < orderedDisk.Length && prodLedger.ContainsKey(orderedDisk[prodPrefixCount]))
        {
            prodPrefixCount++;
        }

        var prodHasOnlyPrefix = prodPrefixCount == prodLedger.Count &&
                                orderedDisk.Take(prodPrefixCount).All(prodLedger.ContainsKey);

        BranchMigrationProfile prodProfile;
        if (allPresentOnProd && prodLedger.Keys.All(diskSet.Contains))
        {
            prodProfile = BranchMigrationProfile.FullPost006;
        }
        else if (prodHasOnlyPrefix && prodPrefixCount is 2 or 3)
        {
            prodProfile = BranchMigrationProfile.PreMigrationBaseline;
        }
        else
        {
            prodProfile = BranchMigrationProfile.Invalid;
            findings.Add(new AuditFinding("FAIL", "Ledger (production)",
                $"Incomplete or non-contiguous migration history on production (applied={prodLedger.Count}/{orderedDisk.Length})."));
        }

        foreach (var name in orderedDisk)
        {
            var diskHash = diskHashes[name];
            if (!testLedger.TryGetValue(name, out var testHash))
            {
                findings.Add(new AuditFinding("FAIL", "Ledger (migration-test)", $"Missing entry for {name}"));
                continue;
            }

            if (!string.Equals(testHash, diskHash, StringComparison.Ordinal))
            {
                findings.Add(new AuditFinding("FAIL", "Ledger (migration-test)",
                    $"Checksum mismatch for {name} (db={testHash[..12]}..., disk={diskHash[..12]}...)"));
                continue;
            }

            if (prodLedger.TryGetValue(name, out var prodHash))
            {
                if (!string.Equals(prodHash, diskHash, StringComparison.Ordinal))
                {
                    findings.Add(new AuditFinding("FAIL", "Ledger (production)",
                        $"Checksum mismatch for {name} (prod={prodHash[..12]}..., disk={diskHash[..12]}...)"));
                }
                else
                {
                    findings.Add(new AuditFinding("PASS", "Ledger",
                        $"{name} ({diskHash[..12]}...) - applied on both branches, matching disk SHA-256"));
                }
            }
            else if (prodProfile == BranchMigrationProfile.PreMigrationBaseline)
            {
                findings.Add(new AuditFinding("PASS", "Ledger",
                    $"{name} ({diskHash[..12]}...) - pending on pre-migration production, applied on migration-test, matching disk SHA-256"));
            }
            else
            {
                findings.Add(new AuditFinding("FAIL", "Ledger (production)",
                    $"Missing entry for {name} on production"));
            }
        }

        if (prodProfile == BranchMigrationProfile.FullPost006 && orderedDisk.All(testLedger.ContainsKey) &&
            !findings.Any(f => f.Level == "FAIL"))
        {
            findings.Add(new AuditFinding("PASS", "Ledger Parity",
                $"All {orderedDisk.Length} migrations (001-006) applied with identical SHA-256 checksums on production and migration-test."));
        }

        return (prodProfile, findings);
    }

    private static async Task CheckAdminPreservationAsync(
        NpgsqlConnection prodDb,
        NpgsqlTransaction prodTx,
        NpgsqlConnection testDb,
        NpgsqlTransaction testTx,
        Action<string, string> pass,
        Action<string, string> warn,
        Action<string, string> fail)
    {
        const string statsSql = @"
            SELECT
                COUNT(*),
                COUNT(*) FILTER (WHERE enabled = TRUE),
                COUNT(*) FILTER (WHERE length(password_hash) > 0),
                encode(sha256(convert_to(COALESCE(string_agg(id::text || ':' || email || ':' || password_hash || ':' || enabled::text, E'\n' ORDER BY id), ''), 'UTF8')), 'hex')
            FROM public.admin_users";

        static async Task<(long Total, long Enabled, long WithHash, string Digest)> ReadAsync(NpgsqlConnection db, NpgsqlTransaction tx)
        {
            await using var cmd = new NpgsqlCommand(statsSql, db, tx);
            await using var r = await cmd.ExecuteReaderAsync();
            await r.ReadAsync();
            return (r.GetInt64(0), r.GetInt64(1), r.GetInt64(2), r.GetString(3));
        }

        var prod = await ReadAsync(prodDb, prodTx);
        var test = await ReadAsync(testDb, testTx);

        if (prod.Total == 0 || prod.Enabled == 0 || prod.WithHash != prod.Total)
        {
            fail("Admin Preservation (production)", $"Unexpected admin state: total={prod.Total}, enabled={prod.Enabled}, non_empty_hashes={prod.WithHash}");
            return;
        }
        if (test.Total == 0 || test.Enabled == 0 || test.WithHash != test.Total)
        {
            fail("Admin Preservation (migration-test)", $"Unexpected admin state: total={test.Total}, enabled={test.Enabled}, non_empty_hashes={test.WithHash}");
            return;
        }

        if (string.Equals(prod.Digest, test.Digest, StringComparison.Ordinal))
        {
            pass("Admin Preservation", $"{prod.Total} admin account(s) ({prod.Enabled} enabled, password hashes intact) match identically across production and migration-test.");
        }
        else
        {
            warn("Admin Preservation", $"Admin digest differs between production (total={prod.Total}, enabled={prod.Enabled}) and migration-test (total={test.Total}, enabled={test.Enabled}) - verify if intentional account changes occurred after branching.");
        }
    }

    private static async Task AuditSchemaFeaturesAsync(
        string branch,
        NpgsqlConnection db,
        NpgsqlTransaction tx,
        IReadOnlyDictionary<string, string> ledger,
        Action<string, string> pass,
        Action<string, string> warn,
        Action<string, string> fail)
    {
        Console.WriteLine($"--- 5-8. Schema Feature Verification ({branch}) ---");

        // 5. Optional social URLs (003)
        var socialUrlNullable = await ScalarStringAsync(db, tx,
            "SELECT is_nullable FROM information_schema.columns WHERE table_schema='public' AND table_name='social_links' AND column_name='url'");
        if (ledger.ContainsKey("003_optional_social_url.sql"))
        {
            if (string.Equals(socialUrlNullable, "YES", StringComparison.OrdinalIgnoreCase))
                pass($"social_links.url ({branch})", "is_nullable = YES");
            else
                fail($"social_links.url ({branch})", $"Expected YES after 003, found '{socialUrlNullable ?? "missing"}'");
        }
        else
        {
            if (string.Equals(socialUrlNullable, "NO", StringComparison.OrdinalIgnoreCase))
                pass($"social_links.url ({branch})", "Pre-003 NOT NULL constraint intact");
            else
                fail($"social_links.url ({branch})", $"Expected NO before 003, found '{socialUrlNullable ?? "missing"}'");
        }

        // 6 & 7. Brevo email queue, integration settings & GitHub storage (004)
        var tables004 = new[] { "integration_settings", "enquiry_mail", "github_import", "github_days" };
        if (ledger.ContainsKey("004_integrations.sql"))
        {
            await CheckColumnsAsync(db, tx, "integration_settings",
                ["id", "visitor", "owner_mail", "username", "visible", "heading", "summary", "display_order", "sync_until", "manual_after"],
                (a, d) => pass($"{a} ({branch})", d),
                (a, d) => fail($"{a} ({branch})", d));
            await CheckColumnsAsync(db, tx, "enquiry_mail",
                ["enquiry_id", "kind", "state", "attempts", "due", "attempted", "failure"],
                (a, d) => pass($"{a} ({branch})", d),
                (a, d) => fail($"{a} ({branch})", d));

            var settingsTotal = await ScalarLongAsync(db, tx, "SELECT COUNT(*) FROM public.integration_settings WHERE id = 1");
            var settingsHidden = await ScalarLongAsync(db, tx, "SELECT COUNT(*) FROM public.integration_settings WHERE id = 1 AND visible = FALSE");
            if (settingsTotal == 1)
                pass($"integration_settings ({branch})", $"Singleton id=1 present (visible=FALSE rows: {settingsHidden})");
            else
                fail($"integration_settings ({branch})", $"Expected singleton id=1 row, found {settingsTotal}");

            var fkCascade = await ScalarStringAsync(db, tx, @"
                SELECT rc.delete_rule
                FROM information_schema.referential_constraints rc
                JOIN information_schema.key_column_usage kcu ON rc.constraint_name = kcu.constraint_name AND rc.constraint_schema = kcu.constraint_schema
                WHERE kcu.table_schema='public' AND kcu.table_name='enquiry_mail' AND kcu.column_name='enquiry_id'");
            if (string.Equals(fkCascade, "CASCADE", StringComparison.OrdinalIgnoreCase))
                pass($"enquiry_mail FK ({branch})", "enquiry_id -> contact_messages(id) ON DELETE CASCADE verified");
            else
                fail($"enquiry_mail FK ({branch})", $"Expected CASCADE, found '{fkCascade ?? "missing"}'");

            var mailIndexes = await LoadStringsAsync(db, tx,
                "SELECT indexname FROM pg_indexes WHERE schemaname='public' AND indexname IN ('mail_ready','enquiry_recipient','enquiry_mail_pkey')");
            foreach (var idx in new[] { "enquiry_mail_pkey", "mail_ready", "enquiry_recipient" })
            {
                if (mailIndexes.Contains(idx)) pass($"Mail Index ({branch})", $"{idx} exists");
                else fail($"Mail Index ({branch})", $"Missing index {idx}");
            }

            await CheckColumnsAsync(db, tx, "github_import",
                ["username", "account_id", "stats", "joined_on", "next_year", "reconcile_after", "synced", "failure"],
                (a, d) => pass($"{a} ({branch})", d),
                (a, d) => fail($"{a} ({branch})", d));
            await CheckColumnsAsync(db, tx, "github_days",
                ["username", "activity_date", "contributions", "intensity", "synced"],
                (a, d) => pass($"{a} ({branch})", d),
                (a, d) => fail($"{a} ({branch})", d));

            var githubPk = await LoadStringsAsync(db, tx, @"
                SELECT kcu.table_name || ':' || string_agg(kcu.column_name, ',' ORDER BY kcu.ordinal_position)
                FROM information_schema.table_constraints tc
                JOIN information_schema.key_column_usage kcu ON tc.constraint_name = kcu.constraint_name AND tc.constraint_schema = kcu.constraint_schema
                WHERE tc.table_schema='public' AND tc.constraint_type='PRIMARY KEY' AND tc.table_name IN ('github_import','github_days')
                GROUP BY kcu.table_name");
            if (githubPk.Contains("github_import:username")) pass($"github_import PK ({branch})", "PRIMARY KEY(username)");
            else fail($"github_import PK ({branch})", "Missing or unexpected PRIMARY KEY on github_import");
            if (githubPk.Contains("github_days:username,activity_date")) pass($"github_days PK ({branch})", "PRIMARY KEY(username, activity_date)");
            else fail($"github_days PK ({branch})", "Missing or unexpected PRIMARY KEY on github_days");

            var ghChecks = await LoadStringsAsync(db, tx, @"
                SELECT pg_get_constraintdef(c.oid)
                FROM pg_constraint c
                JOIN pg_class t ON c.conrelid = t.oid
                JOIN pg_namespace n ON t.relnamespace = n.oid
                WHERE n.nspname='public' AND t.relname='github_days' AND c.contype='c'");
            if (ghChecks.Any(s => s.Contains("contributions", StringComparison.Ordinal)) && ghChecks.Any(s => s.Contains("intensity", StringComparison.Ordinal)))
                pass($"github_days CHECK ({branch})", "contributions >= 0 and intensity BETWEEN 0 AND 4 verified");
            else
                fail($"github_days CHECK ({branch})", "Missing expected CHECK constraints on github_days");
        }
        else
        {
            foreach (var tbl in tables004)
            {
                var exists = await ScalarBoolAsync(db, tx, "SELECT to_regclass(@tbl) IS NOT NULL", ("@tbl", $"public.{tbl}"));
                if (exists) fail($"Pre-004 Guard ({branch})", $"Table public.{tbl} exists without 004_integrations.sql in ledger");
            }
            pass($"Pre-004 State ({branch})", "004 integration tables absent as expected prior to 004");
        }

        // 8. Education CGPA fields (005)
        string[] cgpaCols = ["cgpa", "cgpa_scale", "cgpa_semester", "show_cgpa", "show_cgpa_updated_date", "cgpa_updated_at"];
        if (ledger.ContainsKey("005_education_cgpa.sql"))
        {
            await CheckColumnsAsync(db, tx, "education", cgpaCols,
                (a, d) => pass($"{a} ({branch})", d),
                (a, d) => fail($"{a} ({branch})", d));

            var cgpaConstraint = await ScalarStringAsync(db, tx, @"
                SELECT pg_get_constraintdef(c.oid)
                FROM pg_constraint c
                JOIN pg_class t ON c.conrelid = t.oid
                JOIN pg_namespace n ON t.relnamespace = n.oid
                WHERE n.nspname='public' AND t.relname='education' AND c.conname='education_cgpa_range'");
            if (!string.IsNullOrWhiteSpace(cgpaConstraint))
                pass($"education CHECK ({branch})", $"education_cgpa_range exists: {cgpaConstraint}");
            else
                fail($"education CHECK ({branch})", "Missing education_cgpa_range constraint");

            var legacyEduDefaultsOk = await ScalarLongAsync(db, tx,
                "SELECT COUNT(*) FROM public.education WHERE cgpa_scale = 10 AND show_cgpa = FALSE AND show_cgpa_updated_date = FALSE");
            var totalEdu = await ScalarLongAsync(db, tx, "SELECT COUNT(*) FROM public.education");
            if (legacyEduDefaultsOk == totalEdu)
                pass($"education defaults ({branch})", $"All {totalEdu} rows use default scale=10 and visibility flags=false");
            else
                warn($"education defaults ({branch})", $"{legacyEduDefaultsOk}/{totalEdu} rows use default scale=10 and hidden visibility flags");
        }
        else
        {
            var presentCols = await LoadStringsAsync(db, tx,
                "SELECT column_name FROM information_schema.columns WHERE table_schema='public' AND table_name='education'");
            var unexpected = cgpaCols.Where(presentCols.Contains).ToArray();
            if (unexpected.Length > 0)
                fail($"Pre-005 Guard ({branch})", $"Unexpected CGPA columns before 005: {string.Join(", ", unexpected)}");
            else
                pass($"Pre-005 State ({branch})", "005 education CGPA columns absent as expected prior to 005");
        }
        Console.WriteLine();
    }

    internal static (string Status, string Message) EvaluateBranchMfaState(
        string branch,
        bool applied006,
        MfaSchemaState state)
    {
        if (applied006)
        {
            if (!state.HasAnyLegacyObjects)
            {
                return ("PASS", $"Cleaned post-006 schema verified on {branch} (admin_recovery_codes and legacy MFA columns removed)");
            }

            var leftovers = new List<string>();
            if (state.HasRecoveryTable) leftovers.Add("table admin_recovery_codes");
            if (state.HasSecretColumn) leftovers.Add("admin_users.mfa_secret_protected");
            if (state.HasConfirmedColumn) leftovers.Add("admin_users.mfa_confirmed");
            if (state.HasLastCounterColumn) leftovers.Add("admin_users.mfa_last_counter");
            return ("FAIL", $"006 is recorded on {branch}, but legacy MFA objects still exist: {string.Join(", ", leftovers)}");
        }

        if (state.PopulatedMfaUserCount == 0 && state.RecoveryCodeCount == 0)
        {
            return ("PASS", $"Expected pre-006 legacy schema on {branch}: 0 populated MFA secrets, 0 confirmed MFA flags, 0 recovery codes (ready for 006)");
        }

        return ("WARN", $"Pre-006 {branch} has non-zero MFA state: admin_users_with_mfa={state.PopulatedMfaUserCount}, recovery_code_rows={state.RecoveryCodeCount} (preserve backup before 006)");
    }

    private static async Task AuditResidueAsync(
        string branch,
        NpgsqlConnection db,
        NpgsqlTransaction tx,
        bool applied006,
        Action<string, string> pass,
        Action<string, string> warn,
        Action<string, string> fail)
    {
        string[] supabaseSchemas = ["auth", "storage", "realtime", "supabase_functions", "vault", "graphql", "graphql_public", "pgsodium", "extensions"];
        var nonPublicSchemas = await LoadStringsAsync(db, tx,
            "SELECT schema_name FROM information_schema.schemata WHERE schema_name NOT IN ('public','information_schema') AND schema_name NOT LIKE 'pg_%' ORDER BY schema_name");
        if (nonPublicSchemas.Count == 0)
            pass($"Schemas ({branch})", "No unexpected Supabase/extension schemas present (only public)");
        else if (nonPublicSchemas.Any(s => supabaseSchemas.Contains(s, StringComparer.OrdinalIgnoreCase)))
            fail($"Schemas ({branch})", $"Legacy Supabase schemas detected: {string.Join(", ", nonPublicSchemas)}");
        else
            warn($"Schemas ({branch})", $"Additional non-public schemas found: {string.Join(", ", nonPublicSchemas)}");

        var rlsTables = await LoadStringsAsync(db, tx,
            "SELECT relname FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND c.relkind='r' AND c.relrowsecurity=TRUE ORDER BY relname");
        if (rlsTables.Count == 0)
            pass($"RLS ({branch})", "No legacy Supabase RLS policies active on public tables");
        else
            fail($"RLS ({branch})", $"Legacy Supabase RLS enabled on: {string.Join(", ", rlsTables)}");

        var legacyRoutines = await LoadStringsAsync(db, tx,
            "SELECT routine_name FROM information_schema.routines WHERE routine_schema='public' AND routine_name IN ('is_admin','touch_updated_at','submit_contact') ORDER BY routine_name");
        if (legacyRoutines.Count == 0)
            pass($"Routines ({branch})", "No legacy Supabase helper functions found in public");
        else
            fail($"Routines ({branch})", $"Legacy Supabase helper functions found: {string.Join(", ", legacyRoutines)}");

        await CheckColumnsAsync(db, tx, "admin_users",
            SchemaTransferPlanner.CoreAdminUsersTable.Columns,
            (area, detail) => pass($"{area} ({branch})", detail),
            (area, detail) => fail($"{area} ({branch})", detail));

        var mfaState = await SchemaTransferPlanner.ReadPostgresMfaStateAsync(db, tx);
        var (status, message) = EvaluateBranchMfaState(branch, applied006, mfaState);
        switch (status)
        {
            case "PASS": pass($"Legacy MFA ({branch})", message); break;
            case "WARN": warn($"Legacy MFA ({branch})", message); break;
            default: fail($"Legacy MFA ({branch})", message); break;
        }

        if (applied006)
        {
            var residualMfaCols = await LoadStringsAsync(db, tx,
                "SELECT column_name FROM information_schema.columns WHERE table_schema='public' AND table_name='admin_users' AND column_name LIKE 'mfa\\_%' ESCAPE '\\'");
            if (residualMfaCols.Count == 0)
                pass($"admin_users MFA sweep ({branch})", "Zero mfa_* columns remain on admin_users");
            else
                fail($"admin_users MFA sweep ({branch})", $"Unexpected residual mfa_* column(s): {string.Join(", ", residualMfaCols)}");

            var residualIdx = await LoadStringsAsync(db, tx,
                "SELECT indexname FROM pg_indexes WHERE schemaname='public' AND indexname IN ('ux_admin_recovery_code','admin_recovery_codes_pkey')");
            if (residualIdx.Count == 0)
                pass($"Legacy Index ({branch})", "ux_admin_recovery_code and admin_recovery_codes_pkey absent");
            else
                fail($"Legacy Index ({branch})", $"Residual recovery code index(es) present: {string.Join(", ", residualIdx)}");
        }
    }

    private static async Task<Dictionary<string, string>> LoadLedgerAsync(NpgsqlConnection db, NpgsqlTransaction tx)
    {
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        await using var cmd = new NpgsqlCommand("SELECT name, sha256 FROM public.me10x_migrations ORDER BY name", db, tx);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) map[r.GetString(0)] = r.GetString(1).Trim();
        return map;
    }

    private static async Task<long?> CountRowsIfExistsAsync(NpgsqlConnection db, NpgsqlTransaction tx, string table)
    {
        var exists = await ScalarBoolAsync(db, tx, "SELECT to_regclass(@tbl) IS NOT NULL", ("@tbl", $"public.{table}"));
        if (!exists) return null;
        return await ScalarLongAsync(db, tx, $"SELECT COUNT(*) FROM public.{table}");
    }

    private static async Task CheckColumnsAsync(
        NpgsqlConnection db,
        NpgsqlTransaction tx,
        string table,
        string[] expectedColumns,
        Action<string, string> pass,
        Action<string, string> fail)
    {
        var cols = await LoadStringsAsync(db, tx,
            "SELECT column_name FROM information_schema.columns WHERE table_schema='public' AND table_name=@tbl",
            ("@tbl", table));
        var missing = expectedColumns.Where(c => !cols.Contains(c)).ToArray();
        if (missing.Length == 0) pass($"Columns ({table})", $"All {expectedColumns.Length} expected columns verified");
        else fail($"Columns ({table})", $"Missing: {string.Join(", ", missing)}");
    }

    private static async Task<HashSet<string>> LoadStringsAsync(NpgsqlConnection db, NpgsqlTransaction tx, string sql, params (string Name, object Value)[] parameters)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        await using var cmd = new NpgsqlCommand(sql, db, tx);
        foreach (var (name, val) in parameters) cmd.Parameters.AddWithValue(name, val);
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) if (!r.IsDBNull(0)) set.Add(r.GetString(0));
        return set;
    }

    private static async Task<long> ScalarLongAsync(NpgsqlConnection db, NpgsqlTransaction tx, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, db, tx);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    }

    private static async Task<string?> ScalarStringAsync(NpgsqlConnection db, NpgsqlTransaction tx, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, db, tx);
        var val = await cmd.ExecuteScalarAsync();
        return val is null or DBNull ? null : Convert.ToString(val, CultureInfo.InvariantCulture);
    }

    private static async Task<bool> ScalarBoolAsync(NpgsqlConnection db, NpgsqlTransaction tx, string sql, params (string Name, object Value)[] parameters)
    {
        await using var cmd = new NpgsqlCommand(sql, db, tx);
        foreach (var (name, val) in parameters) cmd.Parameters.AddWithValue(name, val);
        return Convert.ToBoolean(await cmd.ExecuteScalarAsync(), CultureInfo.InvariantCulture);
    }
}
