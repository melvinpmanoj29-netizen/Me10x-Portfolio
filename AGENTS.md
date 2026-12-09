# ME10X engineering guide

Use strict TypeScript and feature-oriented code under `src/features`; keep UI components presentational and put remote data in services/hooks. The target backend is ASP.NET Core and SQL Server. The migration from Supabase is incomplete; do not treat existing Supabase code as the final architecture.

Security constraints: never commit credentials; enforce admin authorization on the server; never use client state as authorization; expose only published content; do not add confidential client work. Use versioned SQL Server migrations and parameterized queries. Do not enable administrative writes or uploads until authentication, authorization, validation, and tests are in place.
