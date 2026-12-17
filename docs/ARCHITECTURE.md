# Architecture

React and Vite serve lazy-loaded React Router pages. TanStack Query hooks use feature services for API reads and invalidate related queries after CMS changes. The public shell and administrator dashboard have separate routes.

ASP.NET Core authenticates administrators, validates writes and serves published data. PortfolioDatabase uses Npgsql for Neon PostgreSQL and SqlClient for local SQL Server. The site_sections registry maps approved section names to components.
