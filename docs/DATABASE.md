# Database

Production uses Neon PostgreSQL with server/migrations-postgres and the PostgresMigrate checksum ledger. Development also supports SQL Server using server/migrations and DevDatabase. Apply only the matching provider scripts. Never change recorded migration files. See [deployment](PRODUCTION_DEPLOYMENT.md) and [pending features](ACTIVITY_AND_EMAIL.md).

The API owns parameterized database access. Publication states are draft, published and archived. Projects also support soft deletion. The API serves published binary media and restricts enquiries to administrators. Back up all data and security keys before migration.
