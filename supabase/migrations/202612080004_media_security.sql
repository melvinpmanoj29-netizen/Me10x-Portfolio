-- Private buckets force every object read through the published metadata policy.
update storage.buckets set public = false where id = 'portfolio-public';
drop policy if exists "published media is readable" on storage.objects;
create policy "read explicitly published assets" on storage.objects for select to anon, authenticated using (
  bucket_id = 'portfolio-public' and exists (select 1 from public.media_assets m where m.bucket = bucket_id and m.storage_path = name and m.status = 'published')
);
alter table public.public_profile add column resume_media_id uuid references public.media_assets(id) on delete set null;
