ALTER TABLE dbo.public_profile ADD
    portrait_media_id uniqueidentifier NULL REFERENCES dbo.media_assets(id),
    portrait_alt nvarchar(500) NULL,
    portrait_visible bit NOT NULL CONSTRAINT DF_profile_portrait_visible DEFAULT 1,
    portrait_position_x tinyint NOT NULL CONSTRAINT DF_profile_portrait_x DEFAULT 50 CHECK (portrait_position_x BETWEEN 0 AND 100),
    portrait_position_y tinyint NOT NULL CONSTRAINT DF_profile_portrait_y DEFAULT 40 CHECK (portrait_position_y BETWEEN 0 AND 100),
    portrait_layout varchar(20) NOT NULL CONSTRAINT DF_profile_portrait_layout DEFAULT 'editorial' CHECK (portrait_layout IN ('editorial','framed'));
