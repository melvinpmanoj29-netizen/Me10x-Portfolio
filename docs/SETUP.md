# Setup

Run `npm ci` and configure only the public VITE variables listed in .env.example. Run `npm run dev` for the frontend. Configure the backend separately through private process settings. See [local development](../README.md), [database](DATABASE.md) and [server tools](../server/README.md).

For local SQL Server provisioning, set ASPNETCORE_ENVIRONMENT to Development and check ConnectionStrings__Portfolio points at the intended local database. Run `dotnet run --project server/AdminProvision -- --setup` in a private terminal. Start the API with `dotnet run --project server/Portfolio.Api`.

Follow [production deployment](PRODUCTION_DEPLOYMENT.md) and [integration setup](ACTIVITY_AND_EMAIL.md) for Render and Cloudflare Pages. Keep service credentials outside the browser.
