-- MFA secrets must be encrypted by ASP.NET Data Protection before storage.
-- No enrollment or login flow is enabled by this schema change.
ALTER TABLE dbo.admin_users ADD mfa_secret_protected varbinary(max) NULL, mfa_confirmed bit NOT NULL CONSTRAINT DF_admin_mfa_confirmed DEFAULT 0, mfa_last_counter bigint NULL;
CREATE TABLE dbo.admin_recovery_codes (id uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(), admin_user_id uniqueidentifier NOT NULL REFERENCES dbo.admin_users(id), code_hash varbinary(64) NOT NULL, used_at datetime2 NULL, created_at datetime2 NOT NULL DEFAULT SYSUTCDATETIME());
