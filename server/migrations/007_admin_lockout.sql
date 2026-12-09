ALTER TABLE dbo.admin_users ADD failed_attempts int NOT NULL CONSTRAINT DF_admin_failed_attempts DEFAULT 0, locked_until datetime2 NULL;
