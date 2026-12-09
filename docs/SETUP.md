# Setup

Create a Supabase project, enable email/password sign-in, and disable public sign-up. Set `VITE_SUPABASE_URL` and `VITE_SUPABASE_PUBLISHABLE_KEY` locally. Link the CLI: `supabase login`, `supabase link --project-ref <ref>`, then `supabase db push`.

Create the first auth user through the Supabase dashboard. In the SQL editor, insert that user ID into `public.admin_users`; do not grant browser clients permission to do so. Set `SUPABASE_PROJECT_ID` and run `npm run supabase:types`. Configure secrets for future Edge Functions only in Supabase, never in `.env` exposed to Vite.

For contact enquiries, configure a Cloudflare Turnstile widget, put its public site key in `VITE_TURNSTILE_SITE_KEY`, and set Edge Function secrets `TURNSTILE_SECRET_KEY` and `SITE_ORIGIN` (the exact browser origin). Deploy the `contact` function with JWT verification disabled, since anonymous visitors submit through it. Apply the contact migration first. The function checks Turnstile and calls a service-role-only database function that limits total submissions to 30 per hour. This global limit protects the database but can deny legitimate submissions under sustained abuse; add a trusted per-client rate limiter before production.

For database policy verification, use a disposable Supabase project or local stack and run `psql <test-database-connection> -v ON_ERROR_STOP=1 -f supabase/tests/anonymous_access.sql`. The script uses a transaction and rolls back its fixtures. It does not verify storage or contact integration. Do not put a database connection string in source control or a shell transcript.
