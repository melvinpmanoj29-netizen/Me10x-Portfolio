# Database

`supabase/migrations/202612080001_initial_schema.sql` defines profiles, trusted admin membership, taxonomy, projects and relations, media, achievements, timelines, services, social links, section/settings configuration, enquiries and audits. All identifiers are UUIDs where appropriate; project slugs and technology slugs are unique; public listing indexes support published ordering.

Publication is represented by `draft`, `published`, and `archived`. Projects additionally use soft deletion. `supabase/seed.sql` includes only user-supplied, non-confidential draft content and no credentials or invented metadata. Generate strongly typed client types with `npm run supabase:types` after setting `SUPABASE_PROJECT_ID`.
