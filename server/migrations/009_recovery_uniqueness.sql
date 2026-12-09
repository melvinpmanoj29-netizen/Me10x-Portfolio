CREATE UNIQUE INDEX UX_admin_recovery_code ON dbo.admin_recovery_codes(admin_user_id, code_hash);
