# ME10X Portfolio — Production Deployment Guide

This guide covers deploying **ME10X Portfolio** to production at ₹0 recurring cost using **Cloudflare Pages** (frontend), **Render Free Docker Web Service** (ASP.NET Core backend), and **Neon Free PostgreSQL** (database), while keeping your local Microsoft SQL Server (`ME10XPortfolioDB`) intact for development and migration.

---

## 1. Architecture Overview

```text
Browser
  ├─► https://me10x-portfolio.pages.dev   (Cloudflare Pages — React + TypeScript + Vite SPA)
  │       │
  │       │ HTTPS CORS + Cookies (SameSite=None; Secure; HttpOnly) + X-CSRF-TOKEN
  │       ▼
  └─► https://<your-render-service>.onrender.com   (Render Docker — .NET 10 ASP.NET Core API)
          │
          │ Encrypted TLS (SslMode=Require, NpgsqlDataSource pooled connections)
          ▼
      Neon PostgreSQL (Project: Me10x-portfolio, Branch: production, Singapore ap-southeast-1)
```

- **Local Development**: Vite (`http://localhost:5173`) proxies `/api` same-origin to Kestrel (`http://localhost:5080`) using local SQL Server (`.\MSSQLSERVER06` -> `ME10XPortfolioDB`).
- **Production**: Cloudflare Pages serves static SPA assets (with `public/_redirects` for client routes); Render runs `server/Portfolio.Api` inside Docker (`Dockerfile`) backed by Neon PostgreSQL; images and PDFs are stored in PostgreSQL `bytea` and served from `/api/media/{id}` and `/api/admin/media/{id}/preview`.

---

## 2. Required Software and Dependencies

- **.NET SDK 10.0** (`dotnet --version` -> `10.0.x`)
- **Node.js 22+ & npm** (for frontend builds and verification)
- **Git** connected to `melvinpmanoj29-netizen/Me10x-Portfolio`
- **Local Microsoft SQL Server** (`.\MSSQLSERVER06`, `ME10XPortfolioDB`) running during data migration
- **Neon account** (`Me10x-portfolio`, AWS Asia Pacific 1 `ap-southeast-1` Singapore, `production` branch)
- **Render account** (Free Web Service plan, Singapore region)
- **Cloudflare Pages** (already deployed at `https://me10x-portfolio.pages.dev`)
- *(Optional locally)* Docker Desktop / Engine to verify the container build before pushing

### Key Backend & Frontend Packages

- `Microsoft.Data.SqlClient` (`6.1.3`) — local SQL Server development & source reads during migration
- `Npgsql` (`10.0.3`) — Neon PostgreSQL runtime connectivity, pooling (`NpgsqlDataSource`), and `PostgresMigrate`
- `System.Security.Cryptography.Pkcs` (`11.0.0`) — Data Protection certificate support

---

## 3. Neon Connection Configuration

From your Neon Console (`Me10x-portfolio` → branch `production` → **Connect**):

1. **Direct connection** (used ONLY for schema migrations and data transfer via `server/PostgresMigrate`):
   ```text
   postgresql://NEON_USER:NEON_PASSWORD@ep-XXXX-direct.ap-southeast-1.aws.neon.tech/neondb?sslmode=require
   ```
2. **Pooled connection** (recommended for Render runtime `ConnectionStrings__Portfolio`):
   ```text
   postgresql://NEON_USER:NEON_PASSWORD@ep-XXXX-pooler.ap-southeast-1.aws.neon.tech/neondb?sslmode=require
   ```

> [!IMPORTANT]
> Never commit real Neon passwords or connection strings into Git. `PortfolioDatabase` enforces `SslMode=Require` and conservative pooling limits (`MaxPoolSize=15`, `MinPoolSize=0`, `ConnectionIdleLifetime=300`, `Timeout=15`, `CommandTimeout=30`, plus bounded transient retry for Neon cold starts).

---

## 4. Secure Local Configuration

Before running migrations locally, set environment variables only in your current PowerShell session (never inside tracked files):

```powershell
# Source SQL Server (read-only during transfer)
$env:SOURCE_SQLSERVER_CONNECTION = "Server=.\MSSQLSERVER06;Database=ME10XPortfolioDB;Integrated Security=true;TrustServerCertificate=true"

# Destination Neon PostgreSQL (DIRECT connection, not pooler)
$env:TARGET_POSTGRES_CONNECTION = "postgresql://NEON_USER:NEON_PASSWORD@ep-XXXX-direct.ap-southeast-1.aws.neon.tech/neondb?sslmode=require"
```

---

## 5. PostgreSQL Schema Migration Commands

Run schema migrations explicitly from your machine using the direct Neon connection string:

```powershell
dotnet run --project server/PostgresMigrate -- --migrate
```

What `--migrate` does:
- Creates the `me10x_migrations` ledger table safely (refusing to run if unrecognized tables already exist without the ledger).
- Applies [server/migrations-postgres/001_initial_schema.sql](file:///e:/projects/My_projects/My-Portfolio/server/migrations-postgres/001_initial_schema.sql) and [002_data_protection_keys.sql](file:///e:/projects/My_projects/My-Portfolio/server/migrations-postgres/002_data_protection_keys.sql) inside transactions.
- Records SHA-256 checksums so already-applied scripts are verified and never re-run destructively.

### Applying Future Schema Migrations Safely

1. Add a new sequentially numbered script under `server/migrations-postgres/` (for example `003_feature_name.sql`).
2. Keep existing scripts unmodified (changing an applied script triggers a checksum mismatch error by design).
3. Test locally against a Neon preview branch first, then run against `production`:
   ```powershell
   $env:TARGET_POSTGRES_CONNECTION = "postgresql://...direct..."
   dotnet run --project server/PostgresMigrate -- --migrate
   ```
4. Never run destructive `DROP TABLE` or database-recreation migrations automatically at API startup.

---

## 6. Existing SQL Server Data Migration Commands

Transfer all existing records, UUIDs, relationships, timestamps, password hashes, and binary `bytea` media from local `ME10XPortfolioDB` into Neon PostgreSQL without altering the source database:

```powershell
# 1. Dry run (read-only check of source row counts, media byte sizes/SHA-256, and destination readiness)
dotnet run --project server/PostgresMigrate -- --dry-run

# 2. Atomic transactional transfer (dependency-ordered across all 19 tables, verifies counts & SHA-256 checksums)
dotnet run --project server/PostgresMigrate -- --transfer

# 3. Independent post-transfer integrity check
dotnet run --project server/PostgresMigrate -- --verify
```

> [!NOTE]
> `--transfer` refuses to run if destination PostgreSQL tables already contain rows, ensuring existing data is never silently overwritten. If your database is completely brand new with no SQL Server data to migrate, seed initial contact settings optionally using `server/seeds-postgres/001_initial_defaults.sql`.

---

## 7. Render Service Creation Instructions

1. Push your verified changes to GitHub (`melvinpmanoj29-netizen/Me10x-Portfolio`).
2. Open the **Render Dashboard** → **New +** → **Web Service** (or **Blueprint** using [render.yaml](file:///e:/projects/My_projects/My-Portfolio/render.yaml)).
3. Connect GitHub repository `melvinpmanoj29-netizen/Me10x-Portfolio`.
4. Select:
   - **Region**: `Singapore` (matches Neon `ap-southeast-1`)
   - **Instance Type**: `Free`
   - **Runtime**: `Docker`
   - **Health Check Path**: `/health`

---

## 8. Exact Render Docker Configuration

- **Dockerfile Path**: `./Dockerfile`
- **Docker Build Context**: `.` (repository root)
- **Docker Command**: Leave blank (uses image `ENTRYPOINT`, which binds `0.0.0.0:${PORT:-8080}`)
- **Exposed Port**: Render injects `PORT` automatically; `Dockerfile` runs as non-root `$APP_UID` using `mcr.microsoft.com/dotnet/aspnet:10.0`.

*(Optional local Docker verification if Docker Desktop is installed)*:

```powershell
docker build -t me10x-portfolio-api .
docker run --rm -p 8080:8080 -e PORT=8080 -e ASPNETCORE_ENVIRONMENT=Production -e Database__Provider=PostgreSql -e ConnectionStrings__Portfolio="postgresql://..." me10x-portfolio-api
```

---

## 9. Required Render Environment Variables

Configure these in **Render → Service → Environment**:

| Variable | Value / Placeholder | Notes |
| --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` | Disables developer exception pages and enables HTTPS cookie/proxy rules |
| `Database__Provider` | `PostgreSql` | Selects `NpgsqlDataSource` provider |
| `ConnectionStrings__Portfolio` | `postgresql://USER:PASSWORD@ep-XXXX-pooler.ap-southeast-1.aws.neon.tech/neondb?sslmode=require` | **Secret** — Neon pooled URI |
| `Cors__AllowedOrigins` | `https://me10x-portfolio.pages.dev` | Exact Cloudflare Pages origin (no trailing slash) |
| `Site__PublicUrl` | `https://me10x-portfolio.pages.dev/` | Canonical public origin |
| `Security__PersistKeysToDatabase` | `true` | Persists ASP.NET auth/CSRF keys in Neon `data_protection_keys` across Render restarts |
| `Security__DataProtectionKey` | `<32-byte-random-base64-or-hex-secret>` | **Secret** — AES-256-GCM encryption key for Data Protection XML in DB |
| `Turnstile__Secret` | `<your-cloudflare-turnstile-secret-key>` | **Secret** — required for `/api/contact` in Production |
| `Turnstile__Hostname` | `me10x-portfolio.pages.dev` | Must match Cloudflare Pages hostname |

Generate a cryptographically random `Security__DataProtectionKey` locally in PowerShell:

```powershell
[Convert]::ToBase64String((1..32 | ForEach-Object { Get-Random -Maximum 256 }))
# Or cryptographically strong via .NET:
[Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
```

---

## 10. Cloudflare Pages Environment Variables

In **Cloudflare Pages → `me10x-portfolio` → Settings → Environment variables (Production)**:

| Variable | Value / Placeholder |
| --- | --- |
| `VITE_API_BASE_URL` | `https://<your-render-service>.onrender.com` *(no trailing slash)* |
| `VITE_SITE_URL` | `https://me10x-portfolio.pages.dev` |
| `VITE_TURNSTILE_SITE_KEY` | `<your-cloudflare-turnstile-site-key>` *(matching `Turnstile__Secret`)* |

> [!WARNING]
> Only `VITE_*` variables listed above belong in Cloudflare Pages. **Never** put `ConnectionStrings__Portfolio`, `DATABASE_URL`, `Security__DataProtectionKey`, or `Turnstile__Secret` into Cloudflare Pages or `VITE_*` variables.

After updating `VITE_API_BASE_URL`, trigger a **Retry deployment / new build** in Cloudflare Pages because Vite embeds `VITE_*` values at build time.

---

## 11. Production Deployment Order

1. **Apply Neon PostgreSQL schema**: run `dotnet run --project server/PostgresMigrate -- --migrate`.
2. **Verify and transfer data**: run `--dry-run`, `--transfer`, and `--verify` against local SQL Server `ME10XPortfolioDB`.
3. **Commit and push** code changes (`Dockerfile`, `.dockerignore`, `render.yaml`, backend & frontend updates) to GitHub.
4. **Deploy Render Web Service** using `Dockerfile`, configure all environment variables above, and wait for `/health` to report live (`{"status":"ok"}`).
5. **Update Cloudflare Pages** environment variable `VITE_API_BASE_URL` to your exact `https://<your-render-service>.onrender.com` URL and **redeploy Cloudflare Pages**.
6. **Verify end-to-end** against live URLs using the checklist below.

---

## 12. Verification Checklist

- [ ] `GET https://<render-service>.onrender.com/health` returns `200 OK` with `{"status":"ok"}`
- [ ] `GET https://<render-service>.onrender.com/api/content/profile` returns JSON profile data (wait up to ~50s if Render free tier was sleeping)
- [ ] `GET https://me10x-portfolio.pages.dev` loads homepage, hero portrait, skills, projects, and social icons
- [ ] Direct browser refresh on `https://me10x-portfolio.pages.dev/projects` and `/resume` works via `public/_redirects`
- [ ] Direct visit to `/admin` when logged out returns `Page not found` (client) / `404` (API) and `/api/admin/profile` returns `401`
- [ ] Hidden shortcut (`Ctrl+Shift+M` or 5 brand taps) opens `/admin/login` → log in with your migrated admin account → CMS dashboard, projects, certificates, image uploads, and media previews work cross-origin
- [ ] Résumé preview renders and **Download PDF** exports updated published content
- [ ] Contact form renders Turnstile challenge (once Turnstile keys are configured) and submits successfully
- [ ] Logout invalidates session cookie (`session_version` increments)

---

## 13. Database Backup and Restore Instructions

- **Before any schema or content migration**: keep local SQL Server `ME10XPortfolioDB` intact as an offline backup and create a Neon snapshot/branch in the Neon Console (`production` → **Branches → Create branch**).
- **Logical backup using `pg_dump`** (with Neon direct URI):
  ```powershell
  pg_dump "postgresql://USER:PASSWORD@ep-XXXX-direct.ap-southeast-1.aws.neon.tech/neondb?sslmode=require" --format=custom --file="me10x_backup_$(Get-Date -Format yyyyMMdd).dump"
  ```
- **Restore using `pg_restore`** (to a clean Neon database/branch):
  ```powershell
  pg_restore --clean --if-exists --dbname="postgresql://USER:PASSWORD@ep-XXXX-direct.ap-southeast-1.aws.neon.tech/neondb?sslmode=require" "me10x_backup_YYYYMMDD.dump"
  ```

---

## 14. Rollback Procedure

- **Backend code regression on Render**: In **Render → Events/Deploys**, click **Rollback to previous deploy** on the last healthy image.
- **Frontend regression on Cloudflare Pages**: In **Cloudflare Pages → Deployments**, click **Rollback to this deployment** on the prior build.
- **Database rollback**:
  - Local `ME10XPortfolioDB` is never modified by `PostgresMigrate`, so you can recreate a fresh Neon branch from Neon point-in-time recovery (within free-tier history window) or restore from `pg_dump` and re-run `--migrate` + `--transfer`.

---

## 15. Free-Tier Limitations

- **Render Free Web Service**: Spins down after ~15 minutes of inactivity. First request after sleep takes ~30–50 seconds (**cold start**); frontend `QueryClient` automatically retries transient cold-start failures. No persistent local disk (handled via `Security__PersistKeysToDatabase=true`). Monthly free runtime hour caps apply.
- **Neon Free PostgreSQL**: 0.5 GB storage per project (monitor large image/PDF uploads via Media Library), compute scales to zero after 5 minutes of inactivity (~1–3s DB wakeup handled by transient connection retry), limited concurrent connections (`MaxPoolSize=15` keeps pool footprint small).

---

## 16. Troubleshooting Guide

- **CORS blocked in browser**: Ensure `Cors__AllowedOrigins` on Render equals `https://me10x-portfolio.pages.dev` with **no trailing slash**, and `VITE_API_BASE_URL` on Cloudflare Pages has **no trailing slash**.
- **Admin login succeeds but `/api/admin/*` still returns 401 in production**: Confirm both `ASPNETCORE_ENVIRONMENT=Production` on Render (enables `SameSite=None; Secure` cookies) and `X-Forwarded-Proto: https` is honored; confirm Cloudflare Pages calls the exact Render `https://` URL.
- **Cookies invalidated after Render sleep/restart**: Ensure migration `002_data_protection_keys.sql` is applied and `Security__PersistKeysToDatabase=true` + `Security__DataProtectionKey` are set on Render.
- **400 Invalid Hostname on Render**: Confirm `AllowedHosts` is `*` (via [appsettings.Production.json](file:///e:/projects/My_projects/My-Portfolio/server/Portfolio.Api/appsettings.Production.json) or Render env var).
- **Contact form shows "temporarily unavailable"**: Ensure `VITE_TURNSTILE_SITE_KEY` (Cloudflare Pages) and `Turnstile__Secret` + `Turnstile__Hostname=me10x-portfolio.pages.dev` (Render) are all configured.
- **`--transfer` refuses due to existing rows**: Neon destination tables already have data. Clear only the intended test Neon branch or create a clean Neon branch before running `--migrate` and `--transfer`.
