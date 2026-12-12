-- Optional initial defaults for a brand-new empty PostgreSQL database (skipped when migrating existing data from SQL Server).
INSERT INTO contact_settings (heading, description)
SELECT 'Let''s work together.', 'Have a project in mind? Tell me what you would like to build.'
WHERE NOT EXISTS (SELECT 1 FROM contact_settings);
