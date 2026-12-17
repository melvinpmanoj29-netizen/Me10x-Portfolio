# ME10X enquiry email, GitHub activity and academic performance

## Feature 03 · Education

Use **Experience & Education → Education → Academic performance** on the relevant record. Enter the score, scale (default 10) and optional semester. Check **Display CGPA publicly**, optionally select **Show last updated date**, and save a published entry. Unchecking visibility retains the score privately. **Remove CGPA** followed by **Save changes** clears the score, semester, timestamp and visibility flags, retaining the grading scale. No personal grades are seeded.

The same editor and validation apply to new and existing records. Decimal scores use up to six whole digits and two fractional digits. Zero is a valid score. The API stamps changes to the score, semester or scale in UTC. Toggling visibility or editing an institution preserves that timestamp. The public query projects private details as null. It disables HTTP caching for education and the CMS invalidates the existing education and résumé queries. No new public endpoint, chart dependency or résumé layout change was needed.

**Schema requirement for all three features** — follow the backup and approval procedure below, including 005_education_cgpa.sql after 004_integrations.sql on PostgreSQL or 018_education_cgpa.sql after 017_integrations.sql on SQL Server. Apply the pending migrations before releasing the matching API. Both add optional fields to education with visibility off by default. Roll back the application first and retain the columns and saved grades. Avoid editing education through outdated clients after rollout.

**Feature 03 verification** — the Release API and production frontend builds, type check and 61 Vitest tests passed. Lint had only the existing router warning. All 18 SQL Server migrations passed against disposable LocalDB. Authenticated API tests covered legacy records, decimal precision, zero, updates to scale and semester, timestamp stability, hidden grades and dates, invalid requests, removal, draft exclusion and no-store headers. The existing email and GitHub integration checks also passed. All five PostgreSQL scripts ran in isolated PGlite, including a legacy education record, constraint rejection and the public visibility query. Chrome exercised the production UI with intercepted fixtures at 1280, 768 and 375 pixels. Run `node scripts/education-browser-check.mjs` after building. Neon and the live site remain untested.

**Feature 03 files created**
- scripts/education-browser-check.mjs
- server/migrations-postgres/005_education_cgpa.sql
- server/migrations/018_education_cgpa.sql
- src/features/portfolio/AcademicPerformance.tsx
- src/features/portfolio/academicPerformance.css

**Feature 03 files modified**, including files shared with Features 01 and 02
- docs/ACTIVITY_AND_EMAIL.md
- server/IntegrationSmoke/IntegrationFixture.cs
- server/IntegrationSmoke/Program.cs
- server/Portfolio.Api/Admin/AdminContentEndpoints.cs
- server/Portfolio.Api/Data/PortfolioDatabase.cs
- server/Portfolio.Api/Program.cs
- src/features/admin/EducationEditor.tsx
- src/features/admin/admin.css
- src/features/admin/adminService.ts
- src/features/portfolio/PublicSection.tsx
- src/features/portfolio/publicService.ts

## Review summary

Two opt-in integrations use the existing React, Vite, TanStack Query and ASP.NET Core 10 application. The repository uses parameterized ADO.NET through PortfolioDatabase, Npgsql in production and SqlClient locally. The Render blueprint sets PostgreSQL, Turnstile and https://me10x-portfolio.pages.dev/. The deployment guide and project seeds identify melvinpmanoj29-netizen. Confirm the actual Render service URL in its dashboard against the supplied https://me10x-portfolio.onrender.com and the existing Pages VITE_API_BASE_URL. No hosting settings were changed.

**Release gate** — apply the schema before deploying the API. The sections query and enquiry list use the new tables even when delivery and publication are off. No commit, push, production migration, account provisioning or deployment was performed. No test mail was sent through Brevo.

**Administrator access** — email and password login issues a server-validated session. Integration controls require the Admin role and CSRF checks on writes.

## Backup, migration and rollback

1. Before release, confirm the intended database, owner role, ledger and pending files. Take a Neon branch or restore point if available. Keep an encrypted custom-format pg_dump backup of the entire database including media, with a tested restore into a separate database. Use a protected connection service or secret manager, never a URL in shell history.
2. After approval, test first on an isolated copy. Set TARGET_POSTGRES_CONNECTION in a private process environment to the **direct** Neon connection for the approved target. From the repository root run `dotnet run --project server/PostgresMigrate -- --migrate`. This runs all pending migrations using the existing hash ledger. Do not use transfer or reseed. Verify 004_integrations.sql in public.me10x_migrations and check existing row counts, media, login and enquiries before switching application versions.
3. On an existing SQL Server development database through 016, apply server/migrations/017_integrations.sql once using the existing versioned migration process. For a fresh test database the integration harness applies all SQL Server files. Never mix provider scripts.
4. The migrations add integration_settings (one row with CMS controls and sync lease), enquiry_mail (one row per enquiry and recipient kind, cascades on explicit enquiry deletion), github_import (cursor, account identity, snapshot and failure per username), github_days (username/date primary key, counts, intensity and sync time). The due-job and recipient indexes support the new reads. Existing messages receive no retroactive mail. No records are reset.
5. For rollback, disable ACTIVITY_SYNC and Email__Enabled, hide the section, wait for in-flight jobs and restore the prior API and frontend builds. Leave additive tables and migration ledger intact. Preserve unsent work for review before re-enabling. If recovery is necessary, restore to a separate database, reconcile later enquiries, media and accepted jobs and validate before switching connections. Never replay accepted notifications indiscriminately.

## Backend configuration and Brevo

Keep the existing Render settings for Database__Provider=PostgreSql, ConnectionStrings__Portfolio (pooled Neon URL), Security__PersistKeysToDatabase, Security__DataProtectionKey, Cors__AllowedOrigins, Turnstile__Secret and Turnstile__Hostname. Set Site__PublicUrl=https://me10x-portfolio.pages.dev/. Retain the existing Pages public site, API and Turnstile site-key variables. None of the secrets below belong in VITE variables. Locally use private process environment variables. The commented .env.example is a reference and is not loaded by .NET automatically.

1. Create a free [Brevo account](https://www.brevo.com/), activate transactional sending, then open Settings → Senders, Domains & Dedicated IPs. Add the ME10X sender, confirm the email verification code and authenticate the sender domain using the DNS records supplied by Brevo. Confirm that the address is approved.
2. Create a dedicated [Brevo API key](https://help.brevo.com/hc/en-us/articles/209467485-Create-and-manage-your-API-keys) for transactional sending. Limit its permissions to sending where available. Store it only in Render as Email__ApiKey. Rotate by replacing the secret, restarting, verifying and revoking the old key.
3. Set Email__Provider=Brevo, Email__SenderName=ME10X, Email__SenderAddress to the verified sender and Email__OwnerAddress to the destination mailbox. The latter appears in visitor messages and Reply-To, so use a public contact address. Set Email__SendAcknowledgement=true, Email__SendOwnerNotification=true and Email__MaxRetryAttempts=3. Leave Email__Enabled=false until approved to send, then set true. Leave Email__ProcessQueue at its default true. The isolated test sets it false to prevent network delivery.
4. In **GitHub & notifications**, select the visitor and owner options and save. Server switches take precedence. Disabled channels skip new jobs and pause current jobs. Missing configuration leaves enquiries working. Check provider limits before enabling, since two emails may be requested per enquiry. Monitor usage and pause sending before exhausting the free allowance.

The contact endpoint retains its challenge, honeypot, field limits and per-IP limit. It suppresses matching recent submissions for 15 minutes and permits up to two visitor acknowledgements per recipient in that window under normal sequential use. This is best-effort for simultaneous requests. The visitor sees only a template and a published service name. The owner receives the full message and a preview with the validated visitor as Reply-To. Text is HTML-encoded. Both use the enquiry UUID as ME10X reference.

The database commit precedes the HTTP success response. A background worker claims each job for 120 seconds, uses the [Brevo HTTPS endpoint](https://developers.brevo.com/reference/send-transac-email) with a 15-second timeout, and saves independent results. Temporary failures back off from 30 seconds, doubling and respecting Retry-After. Accepted means provider acceptance only. A crash after acceptance but before saving the outcome can cause a duplicate. Render sleep can defer retries until the API wakes. No keep-alive requests are used. Open **Enquiries → Edit** for status, failure, last attempt and retry. Resolve the cause before retrying failed mail.

## GitHub and scheduling

1. Create a short-lived [fine-grained personal access token](https://docs.github.com/en/authentication/keeping-your-account-and-data-secure/managing-your-personal-access-tokens) under Settings → Developer settings → Personal access tokens. Select public repositories read-only with no extra organization, private repository, write or administration permissions. Prefer a separate public-only identity. Inspect the first import before publication to confirm that the numbers are appropriate for public display. Only aggregate calendar data is queried. No repository names, commit messages or private content are stored.
2. Set GitHub__Token on Render for the authenticated **Sync saved account** button. For GitHub Actions set repository secrets ACTIVITY_TOKEN and ACTIVITY_DATABASE_URL. Use a separate least-privilege Neon login with TLS, CONNECT on the database, USAGE on public, SELECT on integration_settings, UPDATE only on its sync_until and manual_after columns, and SELECT, INSERT, UPDATE on github_import and github_days. No contact, media, administrator or DDL grants are needed. Set expiry reminders and rotate both token copies before revocation. Protect the default branch and review workflow changes.
3. Keep the section hidden during import. In **GitHub & notifications**, save the username, heading, description and display order. Default order 25 falls between the seeded Skills 20 and Projects 30. The CMS controls visibility independently from collection. Changing username uses a separate history. An unexpected account ID change for an existing username stops updates.
4. Once approved and present on the default branch, set repository variable ACTIVITY_SYNC=true. Run **Actions → Sync GitHub activity → Run workflow** for the initial import. The scheduled workflow runs at minute 17 UTC every hour. It builds the API and executes its --github-sync mode directly against Neon without waking Render. The same command for a configured local test database is `dotnet run --project server/Portfolio.Api --no-launch-profile -- --github-sync`. It requires ConnectionStrings__Portfolio and GitHub__Token. Do not run it against production before approval.
5. Each run refreshes up to 31 recent calendar dates and processes one historical year when due, moving backward to account creation. After a pass it waits a day before the next historical pass. The cursor, upserts and aggregate snapshot commit together. Interrupted imports retry the same year on the next run. Concurrency is limited by the workflow and a four-minute database lease. Manual CMS sync has a ten-minute cooldown. GitHub errors and rate limits retain the prior snapshot and defer work to a later run. Progress and sanitized failures appear in the CMS. Once complete, compare with GitHub and enable visibility.
6. [Scheduled Actions](https://docs.github.com/en/actions/reference/workflows-and-actions/events-that-trigger-workflows#schedule) may be delayed or skipped. Monitor workflow runs, inactivity and token expiry. At hourly cadence expect 672–744 scheduled jobs per month. The timeout is five minutes per job. Verify included runner minutes, Neon compute/storage and provider allowances for the actual account. No paid infrastructure was added. Disable the repository variable or reduce frequency if needed.

## Data and performance

The public endpoint /api/github/activity returns the current year to date, ?year=YYYY selects a calendar year and ?period=365days selects the last 365 dates including today. It returns no hidden account. Daily rows persist without age-based pruning. Dates are GitHub calendar labels interpreted in UTC. Today with confirmed zero keeps yesterday's current streak alive. Missing dates break a streak and incomplete totals are labelled. Longest streak spans years, and the earliest date wins a best-day tie. Snapshot statistics refer to the last successful run. Cached output can lag CMS changes.

The homepage uses the existing ordered section query, a lazy React chunk and TanStack Query per period. The API reads a stored summary and indexed date range. Public cache freshness is 120 seconds with stale-if-error for one hour. No GitHub requests occur on page views. The activity JS chunk measured 5.01 kB, 2.20 kB gzip. No runtime dependencies were added. Real Render cold-start timings and service quotas have not been measured.

## Verification

Run from the repository root with the existing dependencies, Chrome, .NET 10 and the ME10XPortfolioTest LocalDB instance available.

```powershell
npm run typecheck
npm run lint
npm test
npm run build
node scripts/activity-browser-check.mjs
dotnet build server/Portfolio.Api -c Release
dotnet run --project server/SecuritySmoke
dotnet run --project server/PostgresMigrate -- --self-test
dotnet run --project server/IntegrationSmoke -- --integrations
```

- Passed 61 tests across 17 Vitest files, type checking, Vite build and backend Release build (zero backend warnings or errors). Existing router Fast Refresh and mixed NotFoundPage import warnings remain.
- Chrome used intercepted fixtures at widths 1280, 768 and 375 with reduced motion, selection, touch, keyboard and overflow checks. The test uses synthetic data only inside the test harness.
- LocalDB created and removed a unique database. All 17 migrations, actual HTTP enquiry submission, invalid address, replay and duplicate suppression, transactional queue, authenticated settings, missing CSRF, anonymous denial, retry conflict, hidden activity and username isolation passed.
- Mock HTTP providers exercised both email paths, encoding, Reply-To, 429, permanent rejection, reclaimed processing jobs with new worker instances, concurrent claims, GitHub import, repeated upserts, rate-limit fallback and resume. SecuritySmoke included streaks, leap years and gaps. The PostgreSQL utility self-test checks media transfer integrity. All four migration scripts also ran in an isolated PGlite database with a sample outbox insert, calendar upsert and sections query. PGlite was installed only under ignored artifacts for validation.
- Workflow YAML and schedule, concurrency, permission, secret scope and opt-in checks passed locally. No GitHub-hosted workflow execution, live GraphQL call, Brevo delivery, Cloudflare challenge, Neon/Npgsql end-to-end run or real Render suspension test was performed. Local contact tests use the existing loopback challenge.

### Production acceptance after approval

- [ ] Verify backup and migration ledger. Confirm existing media, résumé, skills, projects, certificates, account sessions and old enquiries still work.
- [ ] Deploy the approved backend through Render and frontend through Pages. Check /health, allowed origins, secure cookies and the admin login policy before enabling controls.
- [ ] Confirm failed and expired Turnstile challenges create no enquiry. With explicit mail approval, submit one controlled valid enquiry. Compare both references and provider events, recipient, Reply-To, admin link and mobile email rendering.
- [ ] In staging, test outage and restart, inspect the two statuses and retry a failed job. Verify anonymous and missing-CSRF requests fail.
- [ ] Compare calendar counts and historical years with the public GitHub profile, verify scheduled runs and failure recovery. Check mobile and keyboard navigation, hide the section and confirm the public endpoint no longer serves it after cache expiry.
- [ ] Review runtime and free-tier usage before leaving automation enabled.

## Features 01 and 02 file inventory

Created
- .github/workflows/github-activity.yml
- docs/ACTIVITY_AND_EMAIL.md
- scripts/activity-browser-check.mjs
- server/IntegrationSmoke/IntegrationFixture.cs
- server/Portfolio.Api/Integrations/EnquiryEmail.cs
- server/Portfolio.Api/Integrations/GitHubSync.cs
- server/Portfolio.Api/Integrations/IntegrationEndpoints.cs
- server/Portfolio.Api/Integrations/MailWorker.cs
- server/Portfolio.Api/Integrations/Store.cs
- server/migrations-postgres/004_integrations.sql
- server/migrations/017_integrations.sql
- src/features/admin/Integrations.tsx
- src/features/admin/Integrations.test.tsx
- src/features/portfolio/GitHubActivity.tsx
- src/features/portfolio/GitHubActivity.test.tsx
- src/features/portfolio/activity.css
- src/features/portfolio/activityService.ts

Modified
- .env.example
- server/IntegrationSmoke/Program.cs
- server/Portfolio.Api/Admin/ManagedContentEndpoints.cs
- server/Portfolio.Api/Data/PortfolioDatabase.cs
- server/Portfolio.Api/Program.cs
- server/SecuritySmoke/Program.cs
- src/features/admin/AdminPage.tsx
- src/features/admin/ManagedEditor.tsx
- src/features/portfolio/ContactForm.tsx
- src/features/portfolio/HomePage.tsx
