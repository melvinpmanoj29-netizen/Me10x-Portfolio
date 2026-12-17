CREATE TABLE dbo.integration_settings (
 id int PRIMARY KEY CHECK(id=1),
 visitor bit NOT NULL DEFAULT 1, owner_mail bit NOT NULL DEFAULT 1,
 username varchar(39) NOT NULL, visible bit NOT NULL DEFAULT 0,
 heading nvarchar(200) NOT NULL, summary nvarchar(500) NOT NULL,
 display_order int NOT NULL DEFAULT 25,
 sync_until bigint NOT NULL DEFAULT 0, manual_after bigint NOT NULL DEFAULT 0
);
INSERT INTO dbo.integration_settings(id,username,heading,summary)
 VALUES(1,'melvinpmanoj29-netizen','GitHub Activity','Daily contributions on GitHub.');

CREATE TABLE dbo.enquiry_mail (
 enquiry_id uniqueidentifier NOT NULL REFERENCES dbo.contact_messages(id) ON DELETE CASCADE,
 kind varchar(10) NOT NULL CHECK(kind IN ('visitor','owner')),
 state varchar(20) NOT NULL DEFAULT 'Pending' CHECK(state IN ('Pending','Processing','Accepted','Retry scheduled','Failed')),
 attempts int NOT NULL DEFAULT 0, due bigint NOT NULL DEFAULT 0,
 attempted bigint NULL, failure varchar(80) NULL,
 PRIMARY KEY(enquiry_id,kind)
);
CREATE INDEX mail_ready ON dbo.enquiry_mail(state,due);
CREATE INDEX enquiry_recipient ON dbo.contact_messages(email,created_at);

CREATE TABLE dbo.github_import (
 username varchar(39) PRIMARY KEY, account_id varchar(100) NULL,
 stats nvarchar(max) NULL, joined_on date NULL, next_year int NULL, reconcile_after bigint NOT NULL DEFAULT 0,
 synced bigint NULL, failure varchar(80) NULL
);
CREATE TABLE dbo.github_days (
 username varchar(39) NOT NULL REFERENCES dbo.github_import(username),
 activity_date date NOT NULL, contributions int NOT NULL CHECK(contributions>=0),
 intensity int NOT NULL CHECK(intensity BETWEEN 0 AND 4),
 synced bigint NOT NULL, PRIMARY KEY(username,activity_date)
);
