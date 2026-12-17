# ME10X legacy cleanup report

## Scope and outcome

The active application uses ASP.NET Core email/password authentication, encrypted cookie sessions and server-side Admin authorization. Password-only login is the intended policy. Removed the unused MFA implementation and the retired Supabase application files. Neon PostgreSQL remains the production provider. SQL Server remains available for development. No frontend component, visual styling, deployment pipeline, account, live database, hosted configuration or migration history was changed by this cleanup. The pending email, GitHub and education work remains in the working tree.

## Findings and file inventory

Supabase residue consisted of a Deno contact function, policy test, obsolete seed, ignore entry, setup instructions and historical migration files. The function used a separate service-role connection. The current contact API uses the backend database gateway, validation, Turnstile and the email outbox. Neither current provider uses the retired seed or policy test.

MFA residue included unused secret storage wrappers, enrollment, TOTP verification, counter, Base32 and recovery helpers, offline activation logic, a service registration, SQL translation rules and test setup. Login already used only email and password. No active secondary challenge, settings page, QR setup, provider callback or separate password-change endpoint was found. The interactive password-based AdminProvision utility was preserved.

### Removed
- supabase/functions/contact/index.ts
- supabase/tests/anonymous_access.sql
- supabase/seed.sql
- server/Portfolio.Api/Security/AdminActivation.cs
- server/Portfolio.Api/Security/AdminBootstrap.cs
- server/Portfolio.Api/Security/Base32.cs
- server/Portfolio.Api/Security/MfaCounter.cs
- server/Portfolio.Api/Security/MfaEnrollment.cs
- server/Portfolio.Api/Security/MfaSecrets.cs
- server/Portfolio.Api/Security/RecoveryCodes.cs
- server/Portfolio.Api/Security/Totp.cs

### Modified for this cleanup

- .gitignore (retired CLI temporary directory rule)
- AGENTS.md, README.md, server/README.md
- docs/ARCHITECTURE.md, docs/DATABASE.md, docs/DEPLOYMENT.md, docs/ROADMAP.md, docs/SECURITY.md, docs/SETUP.md
- docs/ACTIVITY_AND_EMAIL.md (corrected the login policy in the pending feature guide)
- server/Portfolio.Api/Program.cs, server/Portfolio.Api/Data/PortfolioDatabase.cs
- server/CmsBrowserSmoke/Program.cs, server/DatabaseSmoke/Program.cs, server/DatabaseSmoke/DatabaseSmoke.csproj
- server/IntegrationSmoke/Program.cs, server/SecuritySmoke/Program.cs

Created LEGACY_CLEANUP_REPORT.md. File lists above describe this cleanup only. The [feature guide](docs/ACTIVITY_AND_EMAIL.md) inventories the earlier pending changes.

### Dependencies and settings

Removed the unused Portfolio.Api project reference from DatabaseSmoke after removing its only API-specific tests. Removed the Deno SDK import with its function. No Supabase or MFA package remained in npm or NuGet manifests. No relevant lockfile needed regeneration. Retained SqlClient, Npgsql, password hashing, cryptography, cookie and Data Protection dependencies. No active legacy keys were found in .env.example, appsettings files, Render blueprint, Vite, Docker or GitHub workflow settings. Removed obsolete setup instructions. No credentials were read out or copied to this report.

## Residual search and schema decisions

Case-insensitive repository search covered Supabase, SDK and key names, MFA, TOTP, TwoFactor, TwoFactorAuthentication, Authenticator, RecoveryCode, MultiFactor and spelling variants, OTP, enrollment and obsolete helper names. Before adding this report the principal search matched eight files. No matches in the active API, frontend, AdminProvision or active deployment environment definitions.

| Location | Classification and reason |
| --- | --- |
| supabase/migrations/202612080001_initial_schema.sql and the other three SQL files in that directory | Immutable historical scripts. Neither current migration runner loads them. Never apply them to Neon. |
| .dockerignore | Excludes the historical directory from the Docker build context. |
| CHANGELOG.md | Historical implementation record, including RLS and the Edge Function. |
| package-lock.json | Two coincidental case-insensitive matches inside SHA-512 integrity strings. Editing these would damage integrity checks. |
| server/migrations/008_admin_mfa.sql and 009_recovery_uniqueness.sql, server/migrations-postgres/001_initial_schema.sql | Immutable schema history, including previous authentication storage. |
| server/PostgresMigrate/Program.cs | Offline transfer column and table mappings preserve existing authentication data during a deliberate provider transfer. No runtime reads, writes or verification by the login API. |
| This report | Audit vocabulary, historical paths and operator checklist. |

**Actively required** — admin_users primary key, email and its uniqueness protections, password_hash, enabled, session_version, failed_attempts and locked_until. Preserve Data Protection keys, migration ledgers and all application content, media, challenge, email, activity and education objects.

**Obsolete but retained for compatibility** — both providers' admin_users.mfa_secret_protected, mfa_confirmed, mfa_last_counter and the confirmation default (DF_admin_mfa_confirmed on SQL Server). Retain admin_recovery_codes including id, admin_user_id, code_hash, used_at and created_at, its primary key, defaults, foreign key and UX_admin_recovery_code uniqueness index. Existing values may be sensitive. Restrict access and preserve them in encrypted backups. None is required to sign in.

**Manual review** — the historical provider scripts refer to auth.users, auth.uid(), is_admin(), touch_updated_at(), submit_contact(), contact_rate_window, publication_status, RLS policies, triggers, storage.objects and portfolio-public/private buckets. They also define similarly named profile, admin, project, content, settings, enquiry and audit objects. Their existence on a remote system was not checked. Do not infer that a same-named Neon object is obsolete. Verify ownership, dependencies, archived data and retention requirements before any disposal.

**Obsolete and safe to drop now** — no live database object was established as empty, independent and approved for deletion. No cleanup DDL is necessary or proposed. A future physical purge would need a separately approved, backed-up versioned migration and matching transfer-tool changes. Never edit old scripts or ledger hashes.

## Verification

| Check | Result |
| --- | --- |
| npm run typecheck, npm run build | Passed. Existing Vite mixed static and dynamic NotFoundPage import warning. |
| npm run lint | Passed with one existing Fast Refresh warning in src/app/router.tsx. |
| npm test | 61 passed across 17 files. |
| Release builds | Portfolio.Api, AdminProvision, DatabaseSmoke, CmsBrowserSmoke and PostgresMigrate passed with zero warnings or errors. DatabaseSmoke was rebuilt after removing its project reference. |
| SecuritySmoke | Passed. Retained cross-provider key-ring encryption, payload confidentiality and purpose isolation tests using Data Protection directly. Media, authorization, URL, provider, streak and date tests passed. |
| IntegrationSmoke --integrations | Passed against a newly created disposable LocalDB database. All 18 SQL Server migrations, valid password, CSRF rejection, anonymous denial, session reuse by another client, Secure and HttpOnly cookie checks, draft upload and anonymous media denial, logout and rejection of the old cookie passed. |
| IntegrationSmoke --integrations --lockout | Passed. Five wrong passwords persisted a lockout. The next request was rate limited. |
| Features 01–03 | Real local HTTP contact submission, duplicate checks, queue persistence, admin retry and conflict, GitHub history, rate-limit recovery, CGPA validation, timestamps, privacy and removal passed. Provider HTTP calls were mocked. |
| PostgreSQL | All five SQL files ran in isolated PGlite. Existing education rows, defaults, constraints and published projection passed. PostgresMigrate --self-test passed its media integrity checks. Tracked migration directories have no Git diff. |
| Chrome against built assets | Activity and education scripts passed at 1280, 768 and 375 pixels. Additional fixture checks passed for anonymous /admin and /admin/login denial, missing routes, project listing and real PDF generation at 1280 and 375 pixels. |
| Existing Playwright suite | **2 passed, 8 failed, 2 skipped**. Both project gallery and metadata cases passed. Desktop and mobile portrait checks failed with missing mypic2.jpeg. Public navigation timed out while the development fixture import and local API proxy were failing. Anonymous admin tests expect a login redirect while the current guard renders a 404. Résumé tests expect the old download link while the current UI generates a PDF. The two opt-in contact cases skipped. No unrelated tests or product behavior were changed to hide failures. |

Session reuse and key persistence were checked separately. No live production restart, remote login, provider delivery, GitHub Actions execution, live Turnstile or Neon end-to-end test was performed. No live emails were sent. Restore the private development portrait locally and run the development checks against an isolated configured API. Review stale browser expectations separately.

## Hosting cleanup after owner review

These are candidate names, not confirmation that any secret exists. Check each environment and consumer first. Revoke unused credentials at the issuer only once dependencies are ruled out.

- **Render** — check SUPABASE_URL, SUPABASE_ANON_KEY, SUPABASE_SERVICE_ROLE_KEY, SUPABASE_PROJECT_ID and any legacy MFA/TOTP-only settings. Review retired function names SITE_ORIGIN and TURNSTILE_SECRET_KEY before removal. Keep Turnstile__Secret, Turnstile__Hostname, Security__DataProtectionKey, key persistence settings, CORS, Site__PublicUrl, Neon connection settings, Email__* and GitHub__Token.
- **Cloudflare Pages** — check preview and production for VITE_SUPABASE_URL, VITE_SUPABASE_ANON_KEY, VITE_SUPABASE_PUBLISHABLE_KEY and unused MFA-only flags. Keep VITE_API_BASE_URL, VITE_SITE_URL and VITE_TURNSTILE_SITE_KEY. Revoke any service-role credential ever exposed to a browser.
- **GitHub Actions** — review repository, organization and environment scopes for SUPABASE_ACCESS_TOKEN, SUPABASE_PROJECT_ID, SUPABASE_DB_PASSWORD, SUPABASE_URL, SUPABASE_ANON_KEY, SUPABASE_SERVICE_ROLE_KEY and any retired authenticator test secrets. Preserve ACTIVITY_TOKEN, ACTIVITY_DATABASE_URL and ACTIVITY_SYNC. No specific legacy MFA variable was found in checked-in configuration.

## Release, backup and rollback

1. No commit, push, production migration or deployment authorized or performed. Review this diff separately from pending features. No cleanup migration is required.
2. Before an approved release, save the prior artifacts and secure configuration. Take a restorable encrypted Neon backup or branch, preserve Data Protection keys and certificates, and test restore to a separate database. Back up SQL Server separately if used.
3. If shipping the pending features together, verify the ledger and follow [the migration guide](docs/ACTIVITY_AND_EMAIL.md) for PostgreSQL 004 and 005 or SQL Server 017 and 018. Apply only missing scripts after approval. No transfer, seed or database reset is needed for cleanup.
4. Use the existing reviewed Render and Pages pipeline. Confirm health, allowed origins, login, session, unauthorized denial, logout, published media, enquiries, scheduled activity, CGPA privacy and the existing security configuration. Finish dashboard cleanup once dependencies are verified.
5. Roll back by restoring matching previous application artifacts and protected configuration. Keep the same key ring and intact database. Leave additive feature migrations and the checksum ledger in place. If recovery is needed, restore to a separate instance and reconcile newer writes before switching connections. Never overwrite production with an older snapshot without review.
