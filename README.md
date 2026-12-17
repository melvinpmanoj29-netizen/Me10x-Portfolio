# ME10X portfolio

React and Vite public portfolio with an ASP.NET Core API and a Neon PostgreSQL production content store. The public site includes project galleries, résumé downloads, dynamic search metadata and an optional profile portrait. Administrators sign in with email and password using server-managed sessions. See [security](docs/SECURITY.md).

Copy `.env.example` to `.env` and configure the public site URL, API URL and Turnstile site key. Install frontend dependencies with `npm install` and start the frontend with `npm run dev`. Configure the API and apply SQL Server migrations as described in [server/README.md](server/README.md). See [deployment instructions](docs/DEPLOYMENT.md) for public routing and SEO configuration.

Run `npm run lint`, `npm run typecheck`, `npm test`, `npm run build`, and `npm run test:e2e` for frontend checks. The server documentation describes the isolated LocalDB integration checks. Production administrator access must remain disabled until the outstanding security and deployment requirements are complete.

## Local public frontend

The dedicated development database is `ME10XPortfolioDB` on `MELDOP\MSSQLSERVER06`; it is separate from LocalDB integration-test databases. `dotnet run --project server/DevDatabase/DevDatabase.csproj` creates only that named database if absent, applies the numbered SQL scripts with a checksum ledger, and seeds the approved public content only when the sections table is empty. It refuses to adopt an unrecognized nonempty database. The existing portrait can be registered with `server/PortraitSeed`; rerunning it preserves any existing portrait. The backend uses SQL scripts and parameterized `Microsoft.Data.SqlClient` queries, not EF Core migrations.

From the project root, start the API in one PowerShell terminal:

```powershell
$env:ASPNETCORE_ENVIRONMENT='Development'
$env:ASPNETCORE_URLS='http://127.0.0.1:5080'
$env:ConnectionStrings__Portfolio='Server=.\MSSQLSERVER06;Database=ME10XPortfolioDB;Integrated Security=True;TrustServerCertificate=True'
dotnet run --no-launch-profile --project server/Portfolio.Api/Portfolio.Api.csproj
```

In another terminal run `npm install` and `npm run dev -- --host 127.0.0.1 --port 5173 --strictPort`, then open `http://localhost:5173`. Vite proxies `/api` to `http://localhost:5080`, so development uses a same-origin browser connection and does not require CORS or an HTTPS development certificate. This is loopback-only development HTTP; use HTTPS and secure deployment configuration outside local development. Leave `VITE_API_BASE_URL` empty for the proxy. The portrait fixture is opt-in through `VITE_USE_PORTRAIT_FIXTURE=true` for visual tests only; otherwise API failures are shown with retry controls. Contact submissions require valid Turnstile configuration, and the résumé download stays hidden until a PDF is published.
