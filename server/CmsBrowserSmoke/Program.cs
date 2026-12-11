using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Identity;
using System.Security.Cryptography;
using System.Diagnostics;
if(args.Length > 1 || args.Length == 1 && args[0] != "--resume") throw new ArgumentException("Supported option: --resume");
var cs=@"Server=.\MSSQLSERVER06;Database=ME10XPortfolioDB;Integrated Security=True;TrustServerCertificate=True";
await using var db=new SqlConnection(cs);await db.OpenAsync();
var id=Guid.NewGuid();var prefix="cms-test-"+id.ToString("N");var email=prefix+"@example.invalid";var password=Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
await using var counts=new SqlCommand("SELECT COUNT(*) FROM dbo.skills",db);var originalCount=Convert.ToInt32(await counts.ExecuteScalarAsync());
try {
 await using(var insert=new SqlCommand("INSERT dbo.admin_users(id,email,password_hash,enabled) VALUES(@id,@email,@hash,1)",db)){insert.Parameters.AddWithValue("@id",id);insert.Parameters.AddWithValue("@email",email);insert.Parameters.AddWithValue("@hash",new PasswordHasher<string>().HashPassword(id.ToString(),password));await insert.ExecuteNonQueryAsync();}
 var start=new ProcessStartInfo("node"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};start.ArgumentList.Add(args.Contains("--resume") ? "scripts/resume-download-check.mjs" : "scripts/cms-browser-check.mjs");start.Environment["CMS_TEST_EMAIL"]=email;start.Environment["CMS_TEST_PASSWORD"]=password;start.Environment["CMS_TEST_PREFIX"]=prefix;
 using var process=Process.Start(start)!;process.OutputDataReceived+=(_,e)=>{if(e.Data is not null)Console.WriteLine(e.Data.Replace(password,"[redacted]").Replace(email,"[test account]"));};process.ErrorDataReceived+=(_,e)=>{if(e.Data is not null)Console.WriteLine(e.Data.Replace(password,"[redacted]").Replace(email,"[test account]"));};process.BeginOutputReadLine();process.BeginErrorReadLine();await process.WaitForExitAsync();if(process.ExitCode!=0)throw new Exception("Browser workflow verification failed.");
}finally{
 await using var cleanup=new SqlCommand("DELETE dbo.project_features WHERE project_id IN(SELECT id FROM dbo.projects WHERE title LIKE @prefix); DELETE dbo.project_technologies WHERE project_id IN(SELECT id FROM dbo.projects WHERE title LIKE @prefix); DELETE dbo.project_media WHERE project_id IN(SELECT id FROM dbo.projects WHERE title LIKE @prefix); DELETE dbo.projects WHERE title LIKE @prefix; DELETE dbo.services WHERE title LIKE @prefix; DELETE dbo.achievements WHERE title LIKE @prefix; DELETE dbo.skills WHERE name LIKE @prefix; DELETE dbo.skill_categories WHERE name LIKE @prefix; DELETE dbo.social_links WHERE label LIKE @prefix; DELETE dbo.contact_messages WHERE name LIKE @prefix; DELETE dbo.media_assets WHERE original_name LIKE @prefix; DELETE dbo.admin_recovery_codes WHERE admin_user_id=@id; DELETE dbo.admin_users WHERE id=@id AND email=@email",db);cleanup.Parameters.AddWithValue("@prefix",prefix+"%");cleanup.Parameters.AddWithValue("@id",id);cleanup.Parameters.AddWithValue("@email",email);await cleanup.ExecuteNonQueryAsync();
 if(Convert.ToInt32(await counts.ExecuteScalarAsync())!=originalCount)throw new Exception("Skill count changed unexpectedly.");Console.WriteLine("Temporary fixtures removed; original skill count preserved: "+originalCount);
}
