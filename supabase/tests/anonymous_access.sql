-- Run only against a disposable local/test project after migrations, as a privileged SQL user.
-- All fixtures and mutations roll back. A raised exception means the test failed.
begin;
insert into public.projects (id,title,slug,status) values
 ('00000000-0000-4000-8000-000000000001','Policy published fixture','policy-published-fixture','published'),
 ('00000000-0000-4000-8000-000000000002','Policy draft fixture','policy-draft-fixture','draft');
set local role anon;
do $$ begin
  if not exists (select 1 from public.projects where id = '00000000-0000-4000-8000-000000000001') then raise exception 'published project not visible'; end if;
  if exists (select 1 from public.projects where id = '00000000-0000-4000-8000-000000000002') then raise exception 'draft visible'; end if;
  if exists (select 1 from public.contact_messages) then raise exception 'contact messages visible'; end if;
  if exists (select 1 from public.audit_logs) then raise exception 'audit logs visible'; end if;
  begin
    insert into public.projects (title,slug) values ('unauthorized','unauthorized-policy-test');
    raise exception 'anonymous project insert succeeded';
  exception when insufficient_privilege then null; end;
  begin
    perform public.submit_contact('Test','test@example.invalid','','A test message', '', null);
    raise exception 'anonymous contact function call succeeded';
  exception when insufficient_privilege then null; end;
end $$;
rollback;
