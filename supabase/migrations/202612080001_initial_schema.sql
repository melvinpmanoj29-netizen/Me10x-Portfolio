-- ME10X portfolio foundation. Apply with `supabase db push`.
create extension if not exists pgcrypto;
create type public.publication_status as enum ('draft', 'published', 'archived');

create table public.profiles (id uuid primary key references auth.users(id) on delete cascade, full_name text, brand_name text, headline text, bio text, availability text, updated_at timestamptz not null default now());
create table public.admin_users (user_id uuid primary key references auth.users(id) on delete cascade, created_at timestamptz not null default now());
create table public.skill_categories (id uuid primary key default gen_random_uuid(), name text not null unique, display_order integer not null default 0, status public.publication_status not null default 'draft', created_at timestamptz not null default now(), updated_at timestamptz not null default now());
create table public.skills (id uuid primary key default gen_random_uuid(), category_id uuid references public.skill_categories(id) on delete set null, name text not null, icon text, description text, is_learning boolean not null default false, featured boolean not null default false, display_order integer not null default 0, status public.publication_status not null default 'draft', created_at timestamptz not null default now(), updated_at timestamptz not null default now());
create table public.technologies (id uuid primary key default gen_random_uuid(), name text not null unique, slug text not null unique, created_at timestamptz not null default now());
create table public.projects (id uuid primary key default gen_random_uuid(), title text not null, slug text not null unique, short_description text, overview text, problem_statement text, solution text, contributions text, architecture text, challenges text, lessons_learned text, project_type text, status public.publication_status not null default 'draft', project_state text, featured boolean not null default false, display_order integer not null default 0, repository_url text, live_demo_url text, seo_title text, seo_description text, deleted_at timestamptz, created_at timestamptz not null default now(), updated_at timestamptz not null default now());
create table public.project_features (id uuid primary key default gen_random_uuid(), project_id uuid not null references public.projects(id) on delete cascade, content text not null, display_order integer not null default 0);
create table public.project_technologies (project_id uuid references public.projects(id) on delete cascade, technology_id uuid references public.technologies(id) on delete restrict, primary key(project_id, technology_id));
create table public.media_assets (id uuid primary key default gen_random_uuid(), bucket text not null, storage_path text not null unique, alt_text text, mime_type text not null, byte_size bigint not null check(byte_size >= 0), status public.publication_status not null default 'draft', created_at timestamptz not null default now());
create table public.project_media (id uuid primary key default gen_random_uuid(), project_id uuid not null references public.projects(id) on delete cascade, media_id uuid not null references public.media_assets(id) on delete restrict, kind text not null default 'image', display_order integer not null default 0, unique(project_id, media_id));
create table public.achievements (id uuid primary key default gen_random_uuid(), title text not null, category text, issuing_organisation text, issue_date date, expiration_date date, description text, credential_id text, verification_url text, certificate_media_id uuid references public.media_assets(id) on delete set null, featured boolean not null default false, display_order integer not null default 0, status public.publication_status not null default 'draft', created_at timestamptz not null default now(), updated_at timestamptz not null default now());
create table public.experiences (id uuid primary key default gen_random_uuid(), organisation text not null, title text not null, description text, work_mode text, start_date date not null, end_date date, display_order integer not null default 0, status public.publication_status not null default 'draft', created_at timestamptz not null default now(), updated_at timestamptz not null default now());
create table public.education (id uuid primary key default gen_random_uuid(), institution text not null, qualification text not null, status text, start_date date, end_date date, description text, display_order integer not null default 0, publication_status public.publication_status not null default 'draft', created_at timestamptz not null default now(), updated_at timestamptz not null default now());
create table public.services (id uuid primary key default gen_random_uuid(), title text not null, description text, display_order integer not null default 0, status public.publication_status not null default 'draft', created_at timestamptz not null default now(), updated_at timestamptz not null default now());
create table public.social_links (id uuid primary key default gen_random_uuid(), platform text not null, url text not null, display_order integer not null default 0, status public.publication_status not null default 'draft', created_at timestamptz not null default now());
create table public.site_sections (id uuid primary key default gen_random_uuid(), section_key text not null unique, title text, description text, layout_variant text not null default 'default', enabled boolean not null default true, display_order integer not null default 0, updated_at timestamptz not null default now());
create table public.site_settings (setting_key text primary key, value jsonb not null, updated_at timestamptz not null default now());
create table public.contact_messages (id uuid primary key default gen_random_uuid(), name text not null, email text not null, service_required text, project_description text not null, budget text, deadline date, created_at timestamptz not null default now());
create table public.audit_logs (id uuid primary key default gen_random_uuid(), actor_id uuid references auth.users(id) on delete set null, action text not null, entity_type text not null, entity_id uuid, metadata jsonb not null default '{}'::jsonb, created_at timestamptz not null default now());

create index projects_public_idx on public.projects(status, featured, display_order) where deleted_at is null;
create index skills_public_idx on public.skills(status, category_id, display_order);
create index achievements_public_idx on public.achievements(status, featured, display_order);
create index contact_messages_created_idx on public.contact_messages(created_at desc);

create or replace function public.is_admin() returns boolean language sql stable security definer set search_path = public as $$ select exists(select 1 from public.admin_users where user_id = auth.uid()) $$;
revoke all on function public.is_admin() from public;
grant execute on function public.is_admin() to anon, authenticated;
create or replace function public.touch_updated_at() returns trigger language plpgsql security invoker as $$ begin new.updated_at = now(); return new; end; $$;
create trigger projects_updated before update on public.projects for each row execute function public.touch_updated_at();
create trigger skills_updated before update on public.skills for each row execute function public.touch_updated_at();
create trigger achievements_updated before update on public.achievements for each row execute function public.touch_updated_at();

alter table public.profiles enable row level security; alter table public.admin_users enable row level security;
alter table public.skill_categories enable row level security; alter table public.skills enable row level security; alter table public.technologies enable row level security; alter table public.projects enable row level security; alter table public.project_features enable row level security; alter table public.project_technologies enable row level security; alter table public.media_assets enable row level security; alter table public.project_media enable row level security; alter table public.achievements enable row level security; alter table public.experiences enable row level security; alter table public.education enable row level security; alter table public.services enable row level security; alter table public.social_links enable row level security; alter table public.site_sections enable row level security; alter table public.site_settings enable row level security; alter table public.contact_messages enable row level security; alter table public.audit_logs enable row level security;
-- Admin membership is provisioned only through trusted SQL/service-role operations; no client policy permits its creation.
create policy "admin users read own membership" on public.admin_users for select using (user_id = auth.uid());
create policy "public reads published projects" on public.projects for select using (status = 'published' and deleted_at is null or public.is_admin());
create policy "public reads published skills" on public.skills for select using (status = 'published' or public.is_admin());
create policy "public reads published categories" on public.skill_categories for select using (status = 'published' or public.is_admin());
create policy "public reads technologies used publicly" on public.technologies for select using (true);
create policy "public reads published achievements" on public.achievements for select using (status = 'published' or public.is_admin());
create policy "public reads published experience" on public.experiences for select using (status = 'published' or public.is_admin());
create policy "public reads published education" on public.education for select using (publication_status = 'published' or public.is_admin());
create policy "public reads published services" on public.services for select using (status = 'published' or public.is_admin());
create policy "public reads published socials" on public.social_links for select using (status = 'published' or public.is_admin());
create policy "public reads enabled sections" on public.site_sections for select using (enabled or public.is_admin());
create policy "admin all profiles" on public.profiles for all using (public.is_admin()) with check (public.is_admin());
create policy "admin all content" on public.projects for all using (public.is_admin()) with check (public.is_admin());
create policy "admin manages skill categories" on public.skill_categories for all using (public.is_admin()) with check (public.is_admin());
create policy "admin manages skills" on public.skills for all using (public.is_admin()) with check (public.is_admin());
create policy "admin manages technologies" on public.technologies for all using (public.is_admin()) with check (public.is_admin());
create policy "admin manages project features" on public.project_features for all using (public.is_admin()) with check (public.is_admin());
create policy "admin manages project technologies" on public.project_technologies for all using (public.is_admin()) with check (public.is_admin());
create policy "admin manages media" on public.media_assets for all using (public.is_admin()) with check (public.is_admin());
create policy "admin manages project media" on public.project_media for all using (public.is_admin()) with check (public.is_admin());
create policy "admin manages achievements" on public.achievements for all using (public.is_admin()) with check (public.is_admin());
create policy "admin manages experience" on public.experiences for all using (public.is_admin()) with check (public.is_admin());
create policy "admin manages education" on public.education for all using (public.is_admin()) with check (public.is_admin());
create policy "admin manages services" on public.services for all using (public.is_admin()) with check (public.is_admin());
create policy "admin manages socials" on public.social_links for all using (public.is_admin()) with check (public.is_admin());
create policy "admin manages sections" on public.site_sections for all using (public.is_admin()) with check (public.is_admin());
create policy "admin manages settings" on public.site_settings for all using (public.is_admin()) with check (public.is_admin());
create policy "admin reads enquiries" on public.contact_messages for select using (public.is_admin());
create policy "admin reads audits" on public.audit_logs for select using (public.is_admin());
-- No public contact insert policy: a Phase 2 Edge Function must validate, rate-limit and CAPTCHA-check messages.

insert into storage.buckets (id, name, public) values ('portfolio-public', 'portfolio-public', true), ('portfolio-private', 'portfolio-private', false) on conflict (id) do nothing;
create policy "published media is readable" on storage.objects for select using (bucket_id = 'portfolio-public');
create policy "admins manage portfolio storage" on storage.objects for all using (bucket_id in ('portfolio-public', 'portfolio-private') and public.is_admin()) with check (bucket_id in ('portfolio-public', 'portfolio-private') and public.is_admin());
