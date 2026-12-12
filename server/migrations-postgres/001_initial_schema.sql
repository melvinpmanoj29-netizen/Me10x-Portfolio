-- PostgreSQL initial schema equivalent to SQL Server migrations 001 through 015.
-- Designed for Neon PostgreSQL (PostgreSQL 16/17). All timestamps are stored in UTC (timestamptz).

CREATE TABLE IF NOT EXISTS media_assets (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    original_name varchar(255) NOT NULL,
    mime_type varchar(100) NOT NULL CHECK (mime_type IN ('image/png', 'image/jpeg', 'image/webp', 'application/pdf')),
    alt_text varchar(500) NULL,
    content bytea NOT NULL CHECK (octet_length(content) BETWEEN 1 AND 5242880),
    status varchar(16) NOT NULL DEFAULT 'draft' CHECK (status IN ('draft', 'published', 'archived')),
    created_at timestamptz NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS skill_categories (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    name varchar(200) NOT NULL UNIQUE,
    description varchar(2000) NULL,
    display_order integer NOT NULL DEFAULT 0,
    status varchar(16) NOT NULL DEFAULT 'draft' CHECK (status IN ('draft', 'published', 'archived'))
);

CREATE TABLE IF NOT EXISTS skills (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    name varchar(200) NOT NULL,
    description text NULL,
    is_learning boolean NOT NULL DEFAULT FALSE,
    status varchar(16) NOT NULL DEFAULT 'draft' CHECK (status IN ('draft', 'published', 'archived')),
    display_order integer NOT NULL DEFAULT 0,
    category_id uuid NULL REFERENCES skill_categories(id),
    media_id uuid NULL REFERENCES media_assets(id)
);

CREATE TABLE IF NOT EXISTS achievements (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    title varchar(300) NOT NULL,
    description text NULL,
    status varchar(16) NOT NULL DEFAULT 'draft' CHECK (status IN ('draft', 'published', 'archived')),
    display_order integer NOT NULL DEFAULT 0,
    media_id uuid NULL REFERENCES media_assets(id),
    issuer varchar(300) NULL,
    kind varchar(100) NULL,
    earned_date date NULL,
    expiration_date date NULL,
    credential_id varchar(300) NULL,
    verification_url varchar(2048) NULL,
    detail text NULL,
    outcomes text NULL,
    associated_skills text NULL,
    pdf_id uuid NULL REFERENCES media_assets(id),
    featured boolean NOT NULL DEFAULT FALSE
);

CREATE TABLE IF NOT EXISTS experiences (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    title varchar(300) NOT NULL,
    organisation varchar(300) NOT NULL,
    description text NULL,
    status varchar(16) NOT NULL DEFAULT 'draft' CHECK (status IN ('draft', 'published', 'archived')),
    display_order integer NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS education (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    qualification varchar(300) NOT NULL,
    institution varchar(300) NOT NULL,
    description text NULL,
    status varchar(16) NOT NULL DEFAULT 'draft' CHECK (status IN ('draft', 'published', 'archived')),
    display_order integer NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS services (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    title varchar(300) NOT NULL,
    description text NULL,
    status varchar(16) NOT NULL DEFAULT 'draft' CHECK (status IN ('draft', 'published', 'archived')),
    display_order integer NOT NULL DEFAULT 0,
    media_id uuid NULL REFERENCES media_assets(id)
);

CREATE TABLE IF NOT EXISTS contact_settings (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    heading varchar(200) NOT NULL,
    description varchar(2000) NULL,
    email varchar(254) NULL,
    email_visible boolean NOT NULL DEFAULT FALSE,
    phone varchar(100) NULL,
    phone_visible boolean NOT NULL DEFAULT FALSE,
    whatsapp varchar(100) NULL,
    whatsapp_visible boolean NOT NULL DEFAULT FALSE,
    location varchar(300) NULL,
    location_visible boolean NOT NULL DEFAULT FALSE,
    availability varchar(300) NULL
);

CREATE TABLE IF NOT EXISTS contact_messages (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    name varchar(120) NOT NULL,
    email varchar(254) NOT NULL,
    service varchar(200) NULL,
    description text NOT NULL CHECK (char_length(description) <= 5000),
    budget varchar(100) NULL,
    deadline date NULL,
    created_at timestamptz NOT NULL DEFAULT NOW(),
    status varchar(30) NOT NULL DEFAULT 'New' CHECK (status IN ('New', 'Read', 'In Progress', 'Replied', 'Closed')),
    notes text NULL
);

CREATE TABLE IF NOT EXISTS contact_challenges (
    id uuid PRIMARY KEY,
    created_at timestamptz NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS social_links (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    platform varchar(100) NOT NULL,
    label varchar(200) NOT NULL,
    url varchar(2048) NOT NULL,
    username varchar(200) NULL,
    icon varchar(100) NULL,
    display_order integer NOT NULL DEFAULT 0,
    status varchar(16) NOT NULL DEFAULT 'draft' CHECK (status IN ('draft', 'published', 'archived')),
    show_footer boolean NOT NULL DEFAULT FALSE
);

CREATE TABLE IF NOT EXISTS public_profile (
    id integer PRIMARY KEY CHECK (id = 1),
    full_name varchar(200) NOT NULL,
    brand_name varchar(100) NOT NULL,
    headline varchar(300) NULL,
    tagline varchar(300) NULL,
    bio text NULL,
    availability varchar(200) NULL,
    status varchar(16) NOT NULL DEFAULT 'draft' CHECK (status IN ('draft', 'published', 'archived')),
    portrait_media_id uuid NULL REFERENCES media_assets(id),
    portrait_alt varchar(500) NULL,
    portrait_visible boolean NOT NULL DEFAULT TRUE,
    portrait_position_x smallint NOT NULL DEFAULT 50 CHECK (portrait_position_x BETWEEN 0 AND 100),
    portrait_position_y smallint NOT NULL DEFAULT 40 CHECK (portrait_position_y BETWEEN 0 AND 100),
    portrait_layout varchar(20) NOT NULL DEFAULT 'editorial' CHECK (portrait_layout IN ('editorial', 'framed')),
    resume_media_id uuid NULL REFERENCES media_assets(id)
);

CREATE TABLE IF NOT EXISTS site_sections (
    section_key varchar(50) PRIMARY KEY,
    title varchar(200) NULL,
    description text NULL,
    enabled boolean NOT NULL DEFAULT FALSE,
    display_order integer NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS projects (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    title varchar(300) NOT NULL,
    slug varchar(200) NOT NULL UNIQUE,
    short_description varchar(1000) NULL,
    overview text NULL,
    problem_statement text NULL,
    solution text NULL,
    contributions text NULL,
    architecture text NULL,
    challenges text NULL,
    lessons_learned text NULL,
    project_type varchar(200) NULL,
    project_state varchar(100) NULL,
    repository_url varchar(2048) NULL,
    live_demo_url varchar(2048) NULL,
    status varchar(16) NOT NULL DEFAULT 'draft' CHECK (status IN ('draft', 'published', 'archived')),
    featured boolean NOT NULL DEFAULT FALSE,
    display_order integer NOT NULL DEFAULT 0,
    deleted_at timestamptz NULL,
    seo_title varchar(200) NULL,
    seo_description varchar(500) NULL,
    cover_id uuid NULL REFERENCES media_assets(id)
);

CREATE TABLE IF NOT EXISTS project_features (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    project_id uuid NOT NULL REFERENCES projects(id),
    content varchar(1000) NOT NULL,
    display_order integer NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS project_technologies (
    project_id uuid NOT NULL REFERENCES projects(id),
    name varchar(200) NOT NULL,
    PRIMARY KEY (project_id, name)
);

CREATE TABLE IF NOT EXISTS project_media (
    project_id uuid NOT NULL REFERENCES projects(id),
    media_id uuid NOT NULL REFERENCES media_assets(id),
    display_order integer NOT NULL DEFAULT 0,
    PRIMARY KEY (project_id, media_id)
);

CREATE INDEX IF NOT EXISTS ix_project_media_display ON project_media (project_id, display_order);

CREATE TABLE IF NOT EXISTS admin_users (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    email varchar(254) NOT NULL UNIQUE,
    password_hash varchar(1024) NOT NULL,
    enabled boolean NOT NULL DEFAULT FALSE,
    session_version integer NOT NULL DEFAULT 0,
    failed_attempts integer NOT NULL DEFAULT 0,
    locked_until timestamptz NULL,
    mfa_secret_protected bytea NULL,
    mfa_confirmed boolean NOT NULL DEFAULT FALSE,
    mfa_last_counter bigint NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_admin_users_email_lower ON admin_users (LOWER(email));

CREATE TABLE IF NOT EXISTS admin_recovery_codes (
    id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
    admin_user_id uuid NOT NULL REFERENCES admin_users(id),
    code_hash bytea NOT NULL,
    used_at timestamptz NULL,
    created_at timestamptz NOT NULL DEFAULT NOW()
);

CREATE UNIQUE INDEX IF NOT EXISTS ux_admin_recovery_code ON admin_recovery_codes (admin_user_id, code_hash);
