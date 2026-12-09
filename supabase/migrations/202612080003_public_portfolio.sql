-- Public profile is distinct from auth-linked private profiles.
create table public.public_profile (id boolean primary key default true check (id), full_name text not null, brand_name text not null, headline text, tagline text, bio text, availability text, status public.publication_status not null default 'draft');
alter table public.public_profile enable row level security;
create policy "published public profile" on public.public_profile for select using (status = 'published' or public.is_admin());
create policy "admin manages public profile" on public.public_profile for all using (public.is_admin()) with check (public.is_admin());
create policy "read features for published projects" on public.project_features for select using (exists (select 1 from public.projects p where p.id = project_id and p.status = 'published' and p.deleted_at is null));
create policy "read technology links for published projects" on public.project_technologies for select using (exists (select 1 from public.projects p where p.id = project_id and p.status = 'published' and p.deleted_at is null));
create policy "read media for published projects" on public.project_media for select using (exists (select 1 from public.projects p where p.id = project_id and p.status = 'published' and p.deleted_at is null));
create policy "read published media metadata" on public.media_assets for select using (status = 'published' and bucket = 'portfolio-public');
