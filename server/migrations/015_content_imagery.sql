ALTER TABLE dbo.projects ADD cover_id uniqueidentifier NULL REFERENCES dbo.media_assets(id);
ALTER TABLE dbo.services ADD media_id uniqueidentifier NULL REFERENCES dbo.media_assets(id);
