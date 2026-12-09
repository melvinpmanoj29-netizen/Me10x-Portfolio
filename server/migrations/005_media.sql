-- Files are stored in SQL Server, outside the web root. Only explicitly published records are served publicly.
CREATE TABLE dbo.media_assets (
  id uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(),
  original_name nvarchar(255) NOT NULL,
  mime_type varchar(100) NOT NULL CHECK (mime_type IN ('image/png','image/jpeg','image/webp','application/pdf')),
  alt_text nvarchar(500) NULL,
  content varbinary(max) NOT NULL CHECK (DATALENGTH(content) BETWEEN 1 AND 5242880),
  status varchar(16) NOT NULL DEFAULT 'draft' CHECK (status IN ('draft','published','archived')),
  created_at datetime2 NOT NULL DEFAULT SYSUTCDATETIME()
);
