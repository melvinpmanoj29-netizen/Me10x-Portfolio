-- Optional development seed. It deliberately contains no accounts, credentials, contact data,
-- certificate IDs/dates/URLs, or confidential client work. All records begin as drafts.
insert into public.public_profile (id, full_name, brand_name, headline, tagline, bio, status) values (true, 'Melvin P Manoj', 'ME10X', 'Full Stack Developer & Computer Science Engineering Student', 'Engineering with purpose. Designing with precision.', 'Computer Science and Engineering student at Jyothi Engineering College, India.', 'draft') on conflict (id) do nothing;
insert into public.site_sections (section_key, title, display_order, enabled) values ('about','About me',10,true),('skills','Technical skills',20,true),('projects','Featured projects',30,true),('experiences','Experience',40,true),('education','Education',50,true),('achievements','Achievements & certifications',60,true),('services','Services',70,true),('contact','Contact',80,true) on conflict (section_key) do nothing;
insert into public.skill_categories (name, display_order, status) values
  ('Programming languages', 10, 'draft'), ('Frontend development', 20, 'draft'),
  ('Backend development', 30, 'draft'), ('Databases', 40, 'draft'),
  ('Development tools', 50, 'draft'), ('Integrations', 60, 'draft'),
  ('Game development', 70, 'draft'), ('Currently learning', 80, 'draft')
on conflict (name) do nothing;

insert into public.skills (category_id, name, is_learning, display_order, status)
select c.id, x.name, x.is_learning, x.display_order, 'draft'::public.publication_status
from (values
 ('Programming languages','C',false,10),('Programming languages','C++',false,20),('Programming languages','Java',false,30),('Programming languages','Python',false,40),('Programming languages','JavaScript',false,50),('Programming languages','TypeScript',false,60),('Programming languages','GDScript',false,70),
 ('Frontend development','React',false,10),('Frontend development','Vite',false,20),('Frontend development','Tailwind CSS',false,30),('Frontend development','Bootstrap',false,40),('Frontend development','Framer Motion',false,50),('Frontend development','React Router',false,60),('Frontend development','Axios',false,70),
 ('Backend development','ASP.NET Core',false,10),('Backend development','Entity Framework Core',false,20),('Backend development','REST APIs',false,30),('Backend development','JWT Authentication',false,40),('Backend development','AutoMapper',false,50),('Backend development','FluentValidation',false,60),
 ('Databases','Microsoft SQL Server',false,10),('Databases','MySQL',false,20),('Development tools','Git',false,10),('Development tools','GitHub',false,20),('Development tools','GitHub Actions',false,30),('Development tools','VS Code',false,40),('Development tools','Visual Studio',false,50),('Development tools','IntelliJ IDEA',false,60),('Development tools','Plesk',false,70),
 ('Integrations','Stripe',false,10),('Integrations','Cloudinary',false,20),('Integrations','Google Sign-In',false,30),('Integrations','Email services',false,40),('Game development','Godot',false,10),('Game development','Blender',false,20),('Game development','GDScript',false,30),('Currently learning','Cybersecurity',true,10),('Currently learning','Penetration testing',true,20)
) as x(category_name, name, is_learning, display_order) join public.skill_categories c on c.name = x.category_name;

insert into public.projects (title, slug, short_description, project_type, status, display_order) values
 ('ME10XLUXE','me10xluxe','Full-stack electronics e-commerce application.','Internship practice project','draft',10),
 ('Lost2Found','lost2found','College lost-and-found management system with item matching and claim management.','Academic software project','draft',20),
 ('ME10X StockDesk','me10x-stockdesk','Offline-first inventory management application with local persistence, backup and restore.','Independent software product','draft',30),
 ('EGG: Reckoning','egg-reckoning','Game development project with a completed 2D version and separate 3D prototype.','Independent game development project','draft',40),
 ('ME10X Gaming','me10x-gaming','Creative project for gaming content, thumbnail design, video production and channel branding.','Creative digital project','draft',50)
on conflict (slug) do nothing;

insert into public.services (title, display_order, status) values
 ('Website development',10,'draft'),('Web application development',20,'draft'),('Custom software development',30,'draft'),('UI implementation',40,'draft'),('Presentation design',50,'draft'),('Thumbnail design',60,'draft'),('Video editing',70,'draft'),('Digital branding',80,'draft');
