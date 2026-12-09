# Security

RLS is enabled on every application table. The `is_admin()` security-definer function checks only the server-owned `admin_users` table. There is no client policy to create administrator membership. Published portfolio records are the only intended anonymous reads; drafts, enquiries and audit logs are admin-only.

Contact submission has intentionally no anonymous insert policy. Phase 2 must use an Edge Function with schema validation, rate limiting and spam controls. Storage is divided into public published assets and private assets; admin-only storage writes are policy-protected. Configure CSP, authentication forms, password recovery, MFA and audit writes in Phase 3.
