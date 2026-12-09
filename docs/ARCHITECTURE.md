# Architecture

The SPA uses React, Vite, React Router, TanStack Query, React Hook Form and Zod. Routes are lazy-loaded: public pages share `AppShell`; `/admin/*` is isolated for future authenticated dashboard code. `components/` contains shared presentation primitives, `features/` contains route domains, and `lib/` owns infrastructure clients/types.

Supabase is the source of truth. The browser uses only the publishable key. Query hooks/services will consume typed database results and invalidate caches after admin mutations. A typed `site_sections` registry in Phase 3 will map approved keys to React components; database content never executes code.
