CREATE TABLE dbo.skill_categories(id uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(),name nvarchar(200) NOT NULL UNIQUE,description nvarchar(2000) NULL,display_order int NOT NULL DEFAULT 0,status varchar(16) NOT NULL DEFAULT 'draft' CHECK(status IN ('draft','published','archived')));
ALTER TABLE dbo.skills ADD category_id uniqueidentifier NULL REFERENCES dbo.skill_categories(id),media_id uniqueidentifier NULL REFERENCES dbo.media_assets(id);
INSERT dbo.skill_categories(name,display_order,status) VALUES ('Programming Languages',10,'published'),('Frontend Development',20,'published'),('Backend Development',30,'published'),('Databases',40,'published'),('Development Tools and Deployment',50,'published'),('Integrations',60,'published'),('Game Development',70,'published'),('Cybersecurity and Currently Learning',80,'published');
UPDATE s SET category_id=c.id FROM dbo.skills s JOIN dbo.skill_categories c ON c.name=CASE
 WHEN s.name IN ('C','C++','Java','Python','JavaScript','TypeScript','GDScript') THEN 'Programming Languages'
 WHEN s.name IN ('React','Vite','Tailwind CSS','Bootstrap','Framer Motion','React Router','Axios') THEN 'Frontend Development'
 WHEN s.name IN ('ASP.NET Core','Entity Framework Core','REST APIs','JWT Authentication','AutoMapper','FluentValidation') THEN 'Backend Development'
 WHEN s.name IN ('Microsoft SQL Server','MySQL') THEN 'Databases'
 WHEN s.name IN ('Git','GitHub','GitHub Actions','VS Code','Visual Studio','IntelliJ IDEA','Plesk') THEN 'Development Tools and Deployment'
 WHEN s.name IN ('Stripe','Cloudinary','Google Sign-In','Email services') THEN 'Integrations'
 WHEN s.name IN ('Godot','Blender') THEN 'Game Development'
 WHEN s.name IN ('Cybersecurity','Penetration testing') THEN 'Cybersecurity and Currently Learning' END WHERE s.category_id IS NULL;
ALTER TABLE dbo.achievements ADD issuer nvarchar(300) NULL,kind nvarchar(100) NULL,earned_date date NULL,expiration_date date NULL,credential_id nvarchar(300) NULL,verification_url nvarchar(2048) NULL,detail nvarchar(max) NULL,outcomes nvarchar(max) NULL,associated_skills nvarchar(max) NULL,pdf_id uniqueidentifier NULL REFERENCES dbo.media_assets(id),featured bit NOT NULL DEFAULT 0;
CREATE TABLE dbo.contact_settings(id uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(),heading nvarchar(200) NOT NULL,description nvarchar(2000) NULL,email nvarchar(254) NULL,email_visible bit NOT NULL DEFAULT 0,phone nvarchar(100) NULL,phone_visible bit NOT NULL DEFAULT 0,whatsapp nvarchar(100) NULL,whatsapp_visible bit NOT NULL DEFAULT 0,location nvarchar(300) NULL,location_visible bit NOT NULL DEFAULT 0,availability nvarchar(300) NULL);
INSERT dbo.contact_settings(heading,description) VALUES ('Let''s work together.','Have a project in mind? Tell me what you would like to build.');
CREATE TABLE dbo.social_links(id uniqueidentifier NOT NULL PRIMARY KEY DEFAULT NEWID(),platform nvarchar(100) NOT NULL,label nvarchar(200) NOT NULL,url nvarchar(2048) NOT NULL,username nvarchar(200) NULL,icon nvarchar(100) NULL,display_order int NOT NULL DEFAULT 0,status varchar(16) NOT NULL DEFAULT 'draft' CHECK(status IN ('draft','published','archived')),show_footer bit NOT NULL DEFAULT 0);
ALTER TABLE dbo.contact_messages ADD status nvarchar(30) NOT NULL DEFAULT 'New' CHECK(status IN ('New','Read','In Progress','Replied','Closed')),notes nvarchar(max) NULL;
CREATE TABLE dbo.contact_challenges(id uniqueidentifier NOT NULL PRIMARY KEY,created_at datetime2 NOT NULL DEFAULT SYSUTCDATETIME());
