-- Serialize submissions to enforce a global ceiling across all function instances.
create table public.contact_rate_window (id boolean primary key default true check (id), window_started timestamptz not null default now(), submissions integer not null default 0);
alter table public.contact_rate_window enable row level security;
insert into public.contact_rate_window(id) values (true);
create function public.submit_contact(p_name text, p_email text, p_service text, p_description text, p_budget text, p_deadline date) returns void
language plpgsql security definer set search_path = public as $$
declare w public.contact_rate_window%rowtype;
begin
  if length(trim(p_name)) not between 1 and 120 or length(trim(p_email)) not between 3 and 254 or p_email !~ '^[^[:space:]@]+@[^[:space:]@]+\.[^[:space:]@]+$' or length(trim(p_description)) not between 10 and 5000 or length(coalesce(p_service,'')) > 200 or length(coalesce(p_budget,'')) > 100 then raise exception 'Invalid input'; end if;
  select * into w from public.contact_rate_window where id = true for update;
  if w.window_started < now() - interval '1 hour' then update public.contact_rate_window set window_started = now(), submissions = 1 where id = true;
  elsif w.submissions >= 30 then raise exception 'Rate limit exceeded';
  else update public.contact_rate_window set submissions = submissions + 1 where id = true; end if;
  insert into public.contact_messages(name,email,service_required,project_description,budget,deadline) values(trim(p_name),trim(p_email),nullif(trim(p_service),''),trim(p_description),nullif(trim(p_budget),''),p_deadline);
end $$;
revoke all on function public.submit_contact(text,text,text,text,text,date) from public, anon, authenticated;
grant execute on function public.submit_contact(text,text,text,text,text,date) to service_role;
