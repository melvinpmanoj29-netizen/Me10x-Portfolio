using Microsoft.Data.SqlClient;
using System.Data;

// Explicit one-time seed. Never replace an existing portrait or a different person's profile.
var cs = Environment.GetEnvironmentVariable("ConnectionStrings__Portfolio");
if (string.IsNullOrWhiteSpace(cs)) throw new InvalidOperationException("Set ConnectionStrings__Portfolio for the intended database.");
var path = Path.GetFullPath(args.Length == 1 ? args[0] : "mypic2.jpeg");
var bytes = await File.ReadAllBytesAsync(path);
if (bytes.Length is < 3 or > 5242880 || bytes[0] != 255 || bytes[1] != 216 || bytes[2] != 255) throw new InvalidOperationException("Expected a JPEG no larger than 5 MB.");
await using var db = new SqlConnection(cs); await db.OpenAsync();
await using var tx = (SqlTransaction)await db.BeginTransactionAsync();
await using var check = new SqlCommand("SELECT id,full_name,portrait_media_id FROM dbo.public_profile WITH (UPDLOCK,HOLDLOCK)", db, tx);
await using var reader = await check.ExecuteReaderAsync();
var hasProfile = await reader.ReadAsync();
if (hasProfile && (reader.GetInt32(0) != 1 || !string.Equals(reader.GetString(1), "Melvin P Manoj", StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException("Existing profile differs; refusing to modify it.");
if (hasProfile && !reader.IsDBNull(2)) { await reader.DisposeAsync(); await tx.RollbackAsync(); Console.WriteLine("Existing portrait preserved; no seed changes made."); return; }
await reader.DisposeAsync();
var id = Guid.NewGuid();
var profileSql = hasProfile ? "UPDATE dbo.public_profile SET portrait_media_id=@id,portrait_alt=@alt WHERE id=1 AND portrait_media_id IS NULL" : "INSERT dbo.public_profile(id,full_name,brand_name,headline,tagline,bio,status,portrait_media_id,portrait_alt,portrait_visible,portrait_position_x,portrait_position_y,portrait_layout) VALUES (1,'Melvin P Manoj','ME10X','Full Stack Developer & Computer Science Engineering Student','Engineering with purpose. Designing with precision.','Computer Science and Engineering student at Jyothi Engineering College, India.','published',@id,@alt,1,50,40,'editorial')";
await using var insert = new SqlCommand("INSERT dbo.media_assets(id,original_name,mime_type,alt_text,content,status) VALUES (@id,'mypic2.jpeg','image/jpeg',@alt,@content,'published'); " + profileSql, db, tx);
insert.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = id;
insert.Parameters.Add("@alt", SqlDbType.NVarChar, 500).Value = "Black-and-white portrait of Melvin P Manoj looking upward";
insert.Parameters.Add("@content", SqlDbType.VarBinary, -1).Value = bytes;
await insert.ExecuteNonQueryAsync(); await tx.CommitAsync();
Console.WriteLine("Seeded the portrait without replacing an existing profile or portrait.");
