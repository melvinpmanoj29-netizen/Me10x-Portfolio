-- Optional database persistence for ASP.NET Core Data Protection keys on stateless free-tier hosts.
CREATE TABLE IF NOT EXISTS data_protection_keys (
    id varchar(200) PRIMARY KEY,
    friendly_name text NOT NULL,
    xml text NOT NULL,
    created_at timestamptz NOT NULL DEFAULT NOW()
);
