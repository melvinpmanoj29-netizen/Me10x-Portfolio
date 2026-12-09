using Microsoft.Data.SqlClient;
using Portfolio.Api.Security;

// Only operates on the dedicated test instance and database; never drops existing data.
const string master = @"Server=(localdb)\ME10XPortfolioTest;Database=master;Integrated Security=true;TrustServerCertificate=true";
if (args.Contains("--apply-project-seo-cms") || args.Contains("--apply-project-seo-preview"))
{
    var name = args.Contains("--apply-project-seo-cms") ? "ME10XPortraitCmsTest" : "ME10XPortraitTest";
    var testCs = new SqlConnectionStringBuilder(master) { InitialCatalog = name }.ConnectionString;
    await using var testDb = new SqlConnection(testCs); await testDb.OpenAsync();
    await using var exists = new SqlCommand("SELECT COL_LENGTH('dbo.projects','seo_title')", testDb);
    if (await exists.ExecuteScalarAsync() is not DBNull) throw new InvalidOperationException("Project SEO migration already applied.");
    await using var migration = new SqlCommand(await File.ReadAllTextAsync(Path.Combine("server", "migrations", "012_project_seo.sql")), testDb);
    await migration.ExecuteNonQueryAsync(); Console.WriteLine($"Applied project SEO migration to isolated {name}."); return;
}
if (args.Contains("--apply-public-media-cms") || args.Contains("--apply-public-media-preview"))
{
    var name = args.Contains("--apply-public-media-cms") ? "ME10XPortraitCmsTest" : "ME10XPortraitTest";
    var testCs = new SqlConnectionStringBuilder(master) { InitialCatalog = name }.ConnectionString;
    await using var testDb = new SqlConnection(testCs); await testDb.OpenAsync();
    await using var exists = new SqlCommand("SELECT COL_LENGTH('dbo.public_profile','resume_media_id')", testDb);
    if (await exists.ExecuteScalarAsync() is not DBNull) throw new InvalidOperationException("Public media migration already applied.");
    await using var migration = new SqlCommand(await File.ReadAllTextAsync(Path.Combine("server", "migrations", "011_public_media.sql")), testDb);
    await migration.ExecuteNonQueryAsync(); Console.WriteLine($"Applied public media migration to isolated {name}."); return;
}
if (args.Contains("--seed-portrait-content"))
{
    var portraitCs = new SqlConnectionStringBuilder(master) { InitialCatalog = "ME10XPortraitTest" }.ConnectionString;
    await using var portraitDb = new SqlConnection(portraitCs); await portraitDb.OpenAsync();
    await using var seed = new SqlCommand(await File.ReadAllTextAsync(Path.Combine("server", "seeds", "001_initial_public_content.sql")), portraitDb);
    await seed.ExecuteNonQueryAsync(); Console.WriteLine("Seeded initial content in isolated ME10XPortraitTest database."); return;
}
if (args.Contains("--create-portrait-database") || args.Contains("--create-portrait-cms-database"))
{
    var databaseName = args.Contains("--create-portrait-cms-database") ? "ME10XPortraitCmsTest" : "ME10XPortraitTest";
    await using var masterDb = new SqlConnection(master); await masterDb.OpenAsync();
    await using var checkPortrait = new SqlCommand("SELECT DB_ID(@name)", masterDb); checkPortrait.Parameters.AddWithValue("@name", databaseName);
    if (await checkPortrait.ExecuteScalarAsync() is not DBNull) throw new InvalidOperationException("Portrait test database already exists; refusing to overwrite it.");
    await using var createPortrait = new SqlCommand($"CREATE DATABASE [{databaseName}]", masterDb); await createPortrait.ExecuteNonQueryAsync();
    var portraitCs = new SqlConnectionStringBuilder(master) { InitialCatalog = databaseName }.ConnectionString;
    await using var portraitDb = new SqlConnection(portraitCs); await portraitDb.OpenAsync();
    foreach (var migrationPath in Directory.GetFiles(Path.Combine("server", "migrations"), "*.sql").Order()) { await using var migration = new SqlCommand(await File.ReadAllTextAsync(migrationPath), portraitDb); await migration.ExecuteNonQueryAsync(); Console.WriteLine($"Applied {Path.GetFileName(migrationPath)}"); }
    if (args.Contains("--create-portrait-cms-database")) { await using var fixture = new SqlCommand("INSERT dbo.public_profile(id,full_name,brand_name,status) VALUES (1,'Isolated CMS fixture','Test','published')", portraitDb); await fixture.ExecuteNonQueryAsync(); }
    Console.WriteLine($"Created isolated {databaseName} database; no existing database was modified."); return;
}
await using (var connection = new SqlConnection(master))
{
    await connection.OpenAsync();
    await using var check = new SqlCommand("SELECT DB_ID('ME10XPortfolioTest')", connection);
    if (await check.ExecuteScalarAsync() is not DBNull) { if (!args.Contains("--resume-after-001") && !args.Contains("--verify-contact") && !args.Contains("--apply-media") && !args.Contains("--test-media") && !args.Contains("--seed-browser") && !args.Contains("--verify-browser") && !args.Contains("--test-skills") && !args.Contains("--apply-session") && !args.Contains("--test-session") && !args.Contains("--apply-lockout") && !args.Contains("--apply-mfa") && !args.Contains("--test-enrollment") && !args.Contains("--apply-recovery") && !args.Contains("--test-recovery") && !args.Contains("--test-activation") && !args.Contains("--apply-portrait")) throw new InvalidOperationException("Test database already exists; refusing to overwrite it."); }
    else { await using var create = new SqlCommand("CREATE DATABASE ME10XPortfolioTest", connection); await create.ExecuteNonQueryAsync(); }
}
var cs = new SqlConnectionStringBuilder(master) { InitialCatalog = "ME10XPortfolioTest" }.ConnectionString;
await using var db = new SqlConnection(cs);
await db.OpenAsync();
if (args.Contains("--apply-portrait"))
{
    await using var exists = new SqlCommand("SELECT COL_LENGTH('dbo.public_profile','portrait_media_id')", db);
    if (await exists.ExecuteScalarAsync() is not DBNull) throw new InvalidOperationException("Portrait columns already exist.");
    await using var migration = new SqlCommand(await File.ReadAllTextAsync(Path.Combine("server", "migrations", "010_profile_portrait.sql")), db);
    await migration.ExecuteNonQueryAsync(); Console.WriteLine("Applied portrait profile migration."); return;
}
if (args.Contains("--test-activation"))
{
    await using var tx = (SqlTransaction)await db.BeginTransactionAsync(); var id = Guid.NewGuid();
    await using var insert = new SqlCommand("INSERT dbo.admin_users(id,email,password_hash,enabled,mfa_confirmed,mfa_secret_protected,mfa_last_counter) VALUES (@id,@email,'test-only',0,1,0x010203,1)", db, tx);
    insert.Parameters.AddWithValue("@id", id); insert.Parameters.AddWithValue("@email", $"{id}@example.invalid"); await insert.ExecuteNonQueryAsync();
    if (await AdminActivation.ActivateAsync(db, id, default, tx)) throw new Exception("Account activated without recovery codes");
    for (var i = 0; i < 8; i++) { await using var recovery = new SqlCommand("INSERT dbo.admin_recovery_codes(admin_user_id,code_hash) VALUES (@id,@hash)", db, tx); recovery.Parameters.AddWithValue("@id", id); recovery.Parameters.AddWithValue("@hash", RecoveryCodes.Hash(RecoveryCodes.Generate())!); await recovery.ExecuteNonQueryAsync(); }
    if (!await AdminActivation.ActivateAsync(db, id, default, tx)) throw new Exception("Account with prerequisites did not activate");
    if (await AdminActivation.ActivateAsync(db, id, default, tx)) throw new Exception("Account activated twice");
    await tx.RollbackAsync(); Console.WriteLine("Activation prerequisites passed; fixture rolled back."); return;
}
if (args.Contains("--apply-recovery"))
{
    await using var exists = new SqlCommand("SELECT COUNT(*) FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.admin_recovery_codes') AND name='UX_admin_recovery_code'", db);
    if (Convert.ToInt32(await exists.ExecuteScalarAsync()) != 0) throw new InvalidOperationException("Recovery index already exists.");
    await using var migration = new SqlCommand(await File.ReadAllTextAsync(Path.Combine("server", "migrations", "009_recovery_uniqueness.sql")), db);
    await migration.ExecuteNonQueryAsync(); Console.WriteLine("Applied recovery uniqueness migration."); return;
}
if (args.Contains("--test-recovery"))
{
    await using var tx = (SqlTransaction)await db.BeginTransactionAsync(); var id = Guid.NewGuid(); var code = RecoveryCodes.Generate(); var hash = RecoveryCodes.Hash(code)!;
    await using var insert = new SqlCommand("INSERT dbo.admin_users(id,email,password_hash,enabled,mfa_confirmed) VALUES (@id,@email,'test-only',1,1); INSERT dbo.admin_recovery_codes(admin_user_id,code_hash) VALUES (@id,@hash);", db, tx);
    insert.Parameters.AddWithValue("@id", id); insert.Parameters.AddWithValue("@email", $"{id}@example.invalid"); insert.Parameters.AddWithValue("@hash", hash); await insert.ExecuteNonQueryAsync();
    if (await RecoveryCodes.ConsumeAsync(db, Guid.NewGuid(), code, default, tx)) throw new Exception("Other account consumed code");
    if (!await RecoveryCodes.ConsumeAsync(db, id, code, default, tx)) throw new Exception("Recovery code not consumed");
    if (await RecoveryCodes.ConsumeAsync(db, id, code, default, tx)) throw new Exception("Recovery code reused");
    await tx.RollbackAsync(); Console.WriteLine("Recovery account isolation and single-use checks passed; fixture rolled back."); return;
}
if (args.Contains("--test-enrollment"))
{
    await using var tx = (SqlTransaction)await db.BeginTransactionAsync(); var id = Guid.NewGuid(); byte[] pending = [1,2,3,4];
    await using var insert = new SqlCommand("INSERT dbo.admin_users(id,email,password_hash,enabled) VALUES (@id,@email,'test-only',0)", db, tx);
    insert.Parameters.AddWithValue("@id", id); insert.Parameters.AddWithValue("@email", $"{id}@example.invalid"); await insert.ExecuteNonQueryAsync();
    if (!await MfaEnrollment.StorePendingAsync(db, id, pending, default, tx)) throw new Exception("Pending enrollment not stored");
    if (await MfaEnrollment.StorePendingAsync(db, id, [4,3,2,1], default, tx)) throw new Exception("Pending enrollment unexpectedly replaced");
    if (await MfaCounter.ConfirmEnrollmentAsync(db, id, [4,3,2,1], 1, default, tx)) throw new Exception("Wrong secret confirmed");
    if (!await MfaCounter.ConfirmEnrollmentAsync(db, id, pending, 1, default, tx)) throw new Exception("Enrollment confirmation failed");
    if (await MfaCounter.ConfirmEnrollmentAsync(db, id, pending, 1, default, tx)) throw new Exception("Enrollment confirmed twice");
    var enabledId = Guid.NewGuid();
    await using var enabled = new SqlCommand("INSERT dbo.admin_users(id,email,password_hash,enabled) VALUES (@id,@email,'test-only',1)", db, tx);
    enabled.Parameters.AddWithValue("@id", enabledId); enabled.Parameters.AddWithValue("@email", $"{enabledId}@example.invalid"); await enabled.ExecuteNonQueryAsync();
    if (await MfaEnrollment.StorePendingAsync(db, enabledId, pending, default, tx)) throw new Exception("Enabled account accepted pending enrollment");
    await tx.RollbackAsync(); Console.WriteLine("MFA enrollment SQL checks passed; fixture rolled back."); return;
}
if (args.Contains("--apply-mfa"))
{
    await using var exists = new SqlCommand("SELECT COL_LENGTH('dbo.admin_users','mfa_confirmed')", db);
    if (await exists.ExecuteScalarAsync() is not DBNull) throw new InvalidOperationException("MFA columns already exist.");
    await using var migration = new SqlCommand(await File.ReadAllTextAsync(Path.Combine("server", "migrations", "008_admin_mfa.sql")), db);
    await migration.ExecuteNonQueryAsync(); Console.WriteLine("Applied MFA storage migration; MFA remains disabled."); return;
}
if (args.Contains("--apply-lockout"))
{
    await using var exists = new SqlCommand("SELECT COL_LENGTH('dbo.admin_users','failed_attempts')", db);
    if (await exists.ExecuteScalarAsync() is not DBNull) throw new InvalidOperationException("Lockout columns already exist.");
    await using var migration = new SqlCommand(await File.ReadAllTextAsync(Path.Combine("server", "migrations", "007_admin_lockout.sql")), db);
    await migration.ExecuteNonQueryAsync(); Console.WriteLine("Applied administrator lockout migration."); return;
}
if (args.Contains("--test-session"))
{
    await using var tx = (SqlTransaction)await db.BeginTransactionAsync(); var id = Guid.NewGuid();
    await using var command = new SqlCommand("INSERT dbo.admin_users(id,email,password_hash,enabled) VALUES (@id,@email,'test-only',1); UPDATE dbo.admin_users SET session_version=session_version+1 WHERE id=@id; SELECT COUNT(*) FROM dbo.admin_users WHERE id=@id AND enabled=1 AND session_version=0;", db, tx);
    command.Parameters.AddWithValue("@id", id); command.Parameters.AddWithValue("@email", $"{id}@example.invalid");
    if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 0) throw new Exception("Old session version was not revoked");
    await tx.RollbackAsync(); Console.WriteLine("Session version revocation query passed; fixture rolled back."); return;
}
if (args.Contains("--apply-session"))
{
    await using var exists = new SqlCommand("SELECT COL_LENGTH('dbo.admin_users','session_version')", db);
    if (await exists.ExecuteScalarAsync() is not DBNull) throw new InvalidOperationException("Session version column already exists.");
    await using var migration = new SqlCommand(await File.ReadAllTextAsync(Path.Combine("server", "migrations", "006_admin_session_version.sql")), db);
    await migration.ExecuteNonQueryAsync(); Console.WriteLine("Applied administrator session version migration."); return;
}
if (args.Contains("--test-skills"))
{
    await using var tx = (SqlTransaction)await db.BeginTransactionAsync();
    var id = Guid.NewGuid();
    await using var command = new SqlCommand("INSERT dbo.skills(id,name,status) VALUES (@id,@name,'draft'); UPDATE dbo.skills SET status='published' WHERE id=@id; SELECT COUNT(*) FROM dbo.skills WHERE id=@id AND status='published';", db, tx);
    command.Parameters.AddWithValue("@id", id); command.Parameters.AddWithValue("@name", "Isolated CMS test");
    if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 1) throw new Exception("Skill persistence check failed");
    await tx.RollbackAsync(); Console.WriteLine("Skill create and publish SQL passed; fixture rolled back."); return;
}
if (args.Contains("--verify-browser"))
{
    await using var verify = new SqlCommand("SELECT COUNT(*) FROM dbo.contact_messages WHERE email=@email AND description=@description", db);
    verify.Parameters.AddWithValue("@email", "browser-test@example.invalid"); verify.Parameters.AddWithValue("@description", "Browser integration test enquiry for isolated database");
    if (Convert.ToInt32(await verify.ExecuteScalarAsync()) < 1) throw new Exception("Browser enquiry was not found");
    Console.WriteLine("Browser enquiry persisted in isolated LocalDB."); return;
}
if (args.Contains("--seed-browser"))
{
    await using var seed = new SqlCommand("IF EXISTS (SELECT 1 FROM dbo.public_profile) OR EXISTS (SELECT 1 FROM dbo.site_sections) THROW 50001, 'Refusing to overwrite existing homepage data', 1; INSERT dbo.public_profile(id,full_name,brand_name,status) VALUES (1,'Test visitor','Test portfolio','published'); INSERT dbo.site_sections(section_key,title,enabled,display_order) VALUES ('contact','Contact',1,1);", db);
    await seed.ExecuteNonQueryAsync(); Console.WriteLine("Seeded test-only homepage content."); return;
}
if (args.Contains("--test-media"))
{
    await using var tx = (SqlTransaction)await db.BeginTransactionAsync();
    await using var command = new SqlCommand("INSERT dbo.media_assets(original_name,mime_type,content,status) VALUES ('draft.png','image/png',0x01,'draft'),('published.png','image/png',0x01,'published'); SELECT COUNT(*) FROM dbo.media_assets WHERE status='published' AND original_name IN ('draft.png','published.png');", db, tx);
    if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 1) throw new Exception("Published media query failed");
    await tx.RollbackAsync(); Console.WriteLine("Media publication query passed; fixtures rolled back."); return;
}
if (args.Contains("--apply-media"))
{
    await using var exists = new SqlCommand("SELECT OBJECT_ID('dbo.media_assets', 'U')", db);
    if (await exists.ExecuteScalarAsync() is not DBNull) throw new InvalidOperationException("Media table already exists; refusing to overwrite it.");
    await using var migration = new SqlCommand(await File.ReadAllTextAsync(Path.Combine("server", "migrations", "005_media.sql")), db);
    await migration.ExecuteNonQueryAsync();
    Console.WriteLine("Applied 005_media.sql to isolated test database."); return;
}
if (args.Contains("--verify-contact"))
{
    await using var verify = new SqlCommand("SELECT COUNT(*) FROM dbo.contact_messages WHERE email=@email AND description=@description", db);
    verify.Parameters.AddWithValue("@email", "contact-test@example.invalid"); verify.Parameters.AddWithValue("@description", "Isolated integration test enquiry");
    var count = Convert.ToInt32(await verify.ExecuteScalarAsync());
    if (count != 1) throw new Exception($"Expected one test enquiry; found {count}.");
    Console.WriteLine("Contact API enquiry persisted in the isolated test database."); return;
}
foreach (var path in Directory.GetFiles(Path.Combine("server", "migrations"), "*.sql").Order())
{
    if (args.Contains("--resume-after-001") && Path.GetFileName(path).StartsWith("001_")) continue;
    await using var command = new SqlCommand(await File.ReadAllTextAsync(path), db);
    await command.ExecuteNonQueryAsync();
    Console.WriteLine($"Applied {Path.GetFileName(path)}");
}
await using (var tx = (SqlTransaction)await db.BeginTransactionAsync())
{
    await using var insert = new SqlCommand("INSERT dbo.contact_messages(name,email,description) VALUES (@name,@email,@description); SELECT COUNT(*) FROM dbo.contact_messages WHERE email=@email", db, tx);
    insert.Parameters.AddWithValue("@name", "Test visitor"); insert.Parameters.AddWithValue("@email", "test@example.invalid"); insert.Parameters.AddWithValue("@description", "Test enquiry for rollback");
    if (Convert.ToInt32(await insert.ExecuteScalarAsync()) != 1) throw new Exception("Contact persistence check failed");
    await tx.RollbackAsync();
}
Console.WriteLine("Contact SQL insert and rollback passed. No HTTP or Turnstile integration was tested.");
