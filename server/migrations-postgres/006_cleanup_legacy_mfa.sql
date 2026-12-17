DO $$
DECLARE
    recovery_count bigint := 0;
    mfa_count bigint := 0;
    has_secret boolean;
    has_confirmed boolean;
    has_counter boolean;
    conds text[] := ARRAY[]::text[];
    check_sql text;
BEGIN
    IF to_regclass('public.admin_recovery_codes') IS NOT NULL THEN
        SELECT COUNT(*) INTO recovery_count FROM public.admin_recovery_codes;
        IF recovery_count > 0 THEN
            RAISE EXCEPTION 'Refusing to drop public.admin_recovery_codes: % legacy recovery code row(s) remain.', recovery_count;
        END IF;
    END IF;

    SELECT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'public' AND table_name = 'admin_users' AND column_name = 'mfa_secret_protected'
    ) INTO has_secret;
    SELECT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'public' AND table_name = 'admin_users' AND column_name = 'mfa_confirmed'
    ) INTO has_confirmed;
    SELECT EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_schema = 'public' AND table_name = 'admin_users' AND column_name = 'mfa_last_counter'
    ) INTO has_counter;

    IF has_secret THEN
        conds := array_append(conds, 'mfa_secret_protected IS NOT NULL');
    END IF;
    IF has_confirmed THEN
        conds := array_append(conds, 'mfa_confirmed = TRUE');
    END IF;
    IF has_counter THEN
        conds := array_append(conds, 'mfa_last_counter IS NOT NULL');
    END IF;

    IF array_length(conds, 1) IS NOT NULL THEN
        check_sql := 'SELECT COUNT(*) FROM public.admin_users WHERE ' || array_to_string(conds, ' OR ');
        EXECUTE check_sql INTO mfa_count;
        IF mfa_count > 0 THEN
            RAISE EXCEPTION 'Refusing to drop legacy MFA columns on public.admin_users: % row(s) contain populated MFA state.', mfa_count;
        END IF;
    END IF;
END $$;

DROP TABLE IF EXISTS public.admin_recovery_codes;

ALTER TABLE public.admin_users
    DROP COLUMN IF EXISTS mfa_secret_protected,
    DROP COLUMN IF EXISTS mfa_confirmed,
    DROP COLUMN IF EXISTS mfa_last_counter;
