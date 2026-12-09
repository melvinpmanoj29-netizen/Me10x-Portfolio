-- Administrator accounts must be provisioned through a trusted offline process.
CREATE TABLE dbo.admin_users (id uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(), email nvarchar(254) NOT NULL UNIQUE, password_hash nvarchar(1024) NOT NULL, enabled bit NOT NULL DEFAULT 0);
