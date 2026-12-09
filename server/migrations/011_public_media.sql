ALTER TABLE dbo.public_profile ADD resume_media_id uniqueidentifier NULL REFERENCES dbo.media_assets(id);
CREATE TABLE dbo.project_media (
    project_id uniqueidentifier NOT NULL REFERENCES dbo.projects(id),
    media_id uniqueidentifier NOT NULL REFERENCES dbo.media_assets(id),
    display_order int NOT NULL DEFAULT 0,
    PRIMARY KEY(project_id, media_id)
);
CREATE INDEX IX_project_media_display ON dbo.project_media(project_id, display_order);
