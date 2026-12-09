-- Increment session_version or disable the account to revoke existing cookies.
ALTER TABLE dbo.admin_users ADD session_version int NOT NULL CONSTRAINT DF_admin_session_version DEFAULT 0;
