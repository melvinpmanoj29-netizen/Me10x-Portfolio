ALTER TABLE dbo.achievements ADD media_id uniqueidentifier NULL REFERENCES dbo.media_assets(id);
