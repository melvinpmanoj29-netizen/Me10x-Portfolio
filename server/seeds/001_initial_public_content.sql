-- Optional initial content based only on supplied information. Run once on an empty content database.
-- Existing rows are never replaced. All writes are in one transaction.
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF EXISTS (SELECT 1 FROM dbo.site_sections) OR EXISTS (SELECT 1 FROM dbo.skills) OR EXISTS (SELECT 1 FROM dbo.projects) OR EXISTS (SELECT 1 FROM dbo.experiences) OR EXISTS (SELECT 1 FROM dbo.education) OR EXISTS (SELECT 1 FROM dbo.achievements) OR EXISTS (SELECT 1 FROM dbo.services)
    THROW 50001, 'Content already exists; refusing to seed.', 1;

INSERT dbo.site_sections(section_key,title,description,enabled,display_order) VALUES
 ('about','About me',NULL,1,10),('skills','Technical skills','Tools and technologies I work with and continue to explore.',1,20),('projects','Featured projects','A selection of software and creative work.',1,30),('experiences','Experience',NULL,1,40),('education','Education',NULL,1,50),('achievements','Achievements & certifications',NULL,1,60),('services','Freelance services','Available for project enquiries and tailored quotes.',1,70),('contact','Contact',NULL,1,80);

INSERT dbo.skills(name,is_learning,status,display_order) VALUES
 ('C',0,'published',10),('C++',0,'published',20),('Java',0,'published',30),('Python',0,'published',40),('JavaScript',0,'published',50),('TypeScript',0,'published',60),('GDScript',0,'published',70),
 ('React',0,'published',80),('Vite',0,'published',90),('Tailwind CSS',0,'published',100),('Bootstrap',0,'published',110),('Framer Motion',0,'published',120),('React Router',0,'published',130),('Axios',0,'published',140),
 ('ASP.NET Core',0,'published',150),('Entity Framework Core',0,'published',160),('REST APIs',0,'published',170),('JWT Authentication',0,'published',180),('AutoMapper',0,'published',190),('FluentValidation',0,'published',200),
 ('Microsoft SQL Server',0,'published',210),('MySQL',0,'published',220),('Git',0,'published',230),('GitHub',0,'published',240),('GitHub Actions',0,'published',250),('VS Code',0,'published',260),('Visual Studio',0,'published',270),('IntelliJ IDEA',0,'published',280),('Plesk',0,'published',290),
 ('Stripe',0,'published',300),('Cloudinary',0,'published',310),('Google Sign-In',0,'published',320),('Email services',0,'published',330),('Godot',0,'published',340),('Blender',0,'published',350),('Cybersecurity',1,'published',360),('Penetration testing',1,'published',370);

INSERT dbo.projects(title,slug,short_description,project_type,repository_url,status,featured,display_order) VALUES
 ('ME10XLUXE','me10xluxe','A full-stack electronics e-commerce application.','Internship practice project','https://github.com/melvinpmanoj29-netizen/ME10XLUXE','published',1,10),
 ('Lost2Found','lost2found','A college lost-and-found management system with item matching and claim management.','Academic software project','https://github.com/melvinpmanoj29-netizen/College-lost-and-found','published',1,20),
 ('ME10X StockDesk','me10x-stockdesk','An offline-first inventory management application with local persistence, backup and restore.','Independent software product',NULL,'published',1,30),
 ('EGG: Reckoning','egg-reckoning','A game development project with a completed 2D version and a separate 3D prototype.','Independent game development project',NULL,'published',0,40),
 ('ME10X Gaming','me10x-gaming','Gaming content creation, thumbnail design, video production and channel branding.','Creative digital project',NULL,'published',0,50);

INSERT dbo.project_technologies(project_id,name) SELECT id,v.name FROM dbo.projects CROSS JOIN (VALUES ('React'),('TypeScript'),('ASP.NET Core'),('Entity Framework Core'),('Microsoft SQL Server'),('Stripe')) v(name) WHERE slug='me10xluxe';
INSERT dbo.project_features(project_id,content,display_order) SELECT id,v.content,v.position FROM dbo.projects CROSS JOIN (VALUES ('Authentication and role-based access',10),('Shopping cart and order management',20),('Payment integration',30),('Administrative analytics',40)) v(content,position) WHERE slug='me10xluxe';

INSERT dbo.experiences(title,organisation,description,status,display_order) VALUES ('Full Stack Development Intern','Kaliweb International','Hybrid internship focused on full-stack development, June–July 2026.','published',10);
INSERT dbo.education(qualification,institution,description,status,display_order) VALUES ('B.Tech Computer Science and Engineering','Jyothi Engineering College','Ongoing','published',10);
INSERT dbo.achievements(title,description,status,display_order) VALUES ('Responsive Web Design','freeCodeCamp','published',10),('Digital 101','NASSCOM FutureSkills','published',20);
INSERT dbo.services(title,status,display_order) VALUES ('Website development','published',10),('Web application development','published',20),('Custom software development','published',30),('UI implementation','published',40),('Presentation design','published',50),('Thumbnail design','published',60),('Video editing','published',70),('Digital branding','published',80);
COMMIT TRANSACTION;
