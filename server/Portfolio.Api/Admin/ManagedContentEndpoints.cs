using Microsoft.AspNetCore.Antiforgery;
using Npgsql;
using Portfolio.Api.Data;
using System.Data;
using System.Data.Common;
using System.Text.Json;
using System.ComponentModel.DataAnnotations;
namespace Portfolio.Api.Admin;

// SQL identifiers come exclusively from this closed, server-owned registry.
public static class ManagedContentEndpoints
{
    private sealed record Field(string Name, string Kind = "text", int Limit = 200, bool Required = false);
    private sealed record Collection(string Table, Field[] Fields, bool Create = true, bool Delete = true);
    private static readonly Dictionary<string, Collection> Collections = new() {
        ["categories"] = new("skill_categories", [new("name",Required:true),new("description",Limit:2000),new("display_order","int"),new("status","status",Required:true)]),
        ["skills"] = new("skills", [new("name",Required:true),new("description",Limit:5000),new("category_id","category"),new("media_id","image"),new("is_learning","bool"),new("display_order","int"),new("status","status",Required:true)]),
        ["certificates"] = new("achievements", [new("title",Limit:300,Required:true),new("description",Limit:5000),new("issuer",Limit:300),new("kind",Limit:100),new("earned_date","date"),new("expiration_date","date"),new("credential_id",Limit:300),new("verification_url","url",2048),new("detail",Limit:20000),new("outcomes",Limit:10000),new("associated_skills",Limit:5000),new("media_id","image"),new("pdf_id","pdf"),new("featured","bool"),new("display_order","int"),new("status","status",Required:true)]),
        ["contact"] = new("contact_settings", [new("heading",Required:true),new("description",Limit:2000),new("email","email",254),new("email_visible","bool"),new("phone","phone",100),new("phone_visible","bool"),new("whatsapp","phone",100),new("whatsapp_visible","bool"),new("location",Limit:300),new("location_visible","bool"),new("availability",Limit:300)],false,false),
        ["social"] = new("social_links", [new("platform",Limit:100,Required:true),new("label",Required:true),new("url","social",2048),new("username"),new("icon",Limit:100),new("display_order","int"),new("status","status",Required:true),new("show_footer","bool")]),
        ["covers"] = new("projects", [new("title",Limit:300,Required:true),new("cover_id","image")],false,false),
        ["services"] = new("services", [new("title",Limit:300,Required:true),new("description",Limit:5000),new("media_id","image"),new("display_order","int"),new("status","status",Required:true)]),
        ["enquiries"] = new("contact_messages", [new("status","enquiry",Required:true),new("notes",Limit:5000)],false,true)
    };
    public static void MapManagedContent(this WebApplication app) {
        var group = app.MapGroup("/api/admin/manage").RequireAuthorization(p=>p.RequireRole("Admin"));
        group.MapGet("/{kind}", async (string kind, PortfolioDatabase database, HttpContext context, CancellationToken ct) => {
            if (!Collections.TryGetValue(kind,out var spec)) return Results.NotFound();
            context.Response.Headers.CacheControl="no-store";
            await using var db=await database.OpenConnectionAsync(ct);
            if (kind=="enquiries") return Results.Ok(await Rows(db,"""
                SELECT m.id,m.name,m.email,m.service,m.description,m.budget,m.deadline,m.created_at,m.status,m.notes,
                    v.state AS visitor_state,v.attempted AS visitor_attempt,v.failure AS visitor_failure,
                    o.state AS owner_state,o.attempted AS owner_attempt,o.failure AS owner_failure
                FROM dbo.contact_messages m
                LEFT JOIN dbo.enquiry_mail v ON v.enquiry_id=m.id AND v.kind='visitor'
                LEFT JOIN dbo.enquiry_mail o ON o.enquiry_id=m.id AND o.kind='owner'
                ORDER BY m.created_at DESC
                """,ct));
            var fields="id,"+string.Join(",",spec.Fields.Select(f=>f.Name));
            return Results.Ok(await Rows(db,$"SELECT {fields} FROM dbo.{spec.Table}"+(kind=="covers"?" WHERE deleted_at IS NULL":""),ct));
        });
        group.MapMethods("/{kind}/{id:guid}",["PUT","DELETE"],async (string kind,Guid id,HttpContext context,PortfolioDatabase database,IAntiforgery antiforgery,CancellationToken ct)=>await Write(kind,id,context,database,antiforgery,ct));
        group.MapPost("/{kind}",async (string kind,HttpContext context,PortfolioDatabase database,IAntiforgery antiforgery,CancellationToken ct)=>await Write(kind,null,context,database,antiforgery,ct));
        app.MapGet("/api/admin/media/{id:guid}/preview",async (Guid id,HttpContext context,PortfolioDatabase database,CancellationToken ct)=> {
            await using var db=await database.OpenConnectionAsync(ct);
            await using var cmd=PortfolioDatabase.CreateCommand(db,"SELECT mime_type,content FROM dbo.media_assets WHERE id=@id");
            PortfolioDatabase.AddParam(cmd,"@id",DbType.Guid,id);
            await using var reader=await cmd.ExecuteReaderAsync(ct);if(!await reader.ReadAsync(ct))return Results.NotFound();
            context.Response.Headers.CacheControl="no-store";context.Response.Headers.XContentTypeOptions="nosniff";context.Response.Headers.ContentSecurityPolicy="sandbox";
            return Results.File((byte[])reader[1],reader.GetString(0));
        }).RequireAuthorization(p=>p.RequireRole("Admin"));
    }
    private static async Task<IResult> Write(string kind,Guid? id,HttpContext context,PortfolioDatabase database,IAntiforgery csrf,CancellationToken ct) {
        if(!Collections.TryGetValue(kind,out var spec))return Results.NotFound();
        try {await csrf.ValidateRequestAsync(context);}catch(AntiforgeryValidationException){return Results.BadRequest();}
        if(context.Request.ContentLength>100000)return Results.BadRequest();
        await using var db=await database.OpenConnectionAsync(ct);
        if(context.Request.Method=="DELETE") {
            if(!spec.Delete)return Results.BadRequest();
            await using var del=PortfolioDatabase.CreateCommand(db,$"DELETE FROM dbo.{spec.Table} WHERE id=@id");
            PortfolioDatabase.AddParam(del,"@id",DbType.Guid,id!.Value);
            try{return await del.ExecuteNonQueryAsync(ct)==1?Results.NoContent():Results.NotFound();}catch(DbException e)when(PortfolioDatabase.IsForeignKeyViolation(e)){return Results.Conflict(new{error="This record is referenced. Remove or reassign its references first."});}
        }
        if(id is null&&!spec.Create)return Results.BadRequest();
        JsonDocument body;try{body=await JsonDocument.ParseAsync(context.Request.Body,cancellationToken:ct);}catch(JsonException){return Results.BadRequest();}
        using(body) {
            if(body.RootElement.ValueKind!=JsonValueKind.Object)return Results.BadRequest();
            await using var cmd=PortfolioDatabase.CreateCommand(db,string.Empty);
            foreach(var f in spec.Fields) {
                var present=body.RootElement.TryGetProperty(f.Name,out var json)&&json.ValueKind!=JsonValueKind.Null;
                object value=DBNull.Value;
                var dbType=f.Kind switch {"bool"=>DbType.Boolean,"int"=>DbType.Int32,"date"=>DbType.Date,"image" or "pdf" or "category"=>DbType.Guid,_=>DbType.String};
                if(f.Kind=="bool") {if(present&&json.ValueKind is not (JsonValueKind.True or JsonValueKind.False))return Results.BadRequest();value=present&&json.GetBoolean();}
                else if(f.Kind=="int"){if(present&&(json.ValueKind!=JsonValueKind.Number||!json.TryGetInt32(out var n)||n<0||n>10000))return Results.BadRequest();value=present?json.GetInt32():0;}
                else {
                    if(present&&json.ValueKind!=JsonValueKind.String)return Results.BadRequest();
                    var text=present?json.GetString()?.Trim():null;
                    if(f.Required&&string.IsNullOrEmpty(text)||text?.Length>f.Limit&&f.Kind is not ("image" or "pdf" or "category"))return Results.BadRequest(new{error=$"Invalid {f.Name}"});
                    if(!string.IsNullOrEmpty(text)) {
                        if(f.Kind=="status"&&text is not ("draft" or "published" or "archived"))return Results.BadRequest();
                        if(f.Kind=="enquiry"&&text is not ("New" or "Read" or "In Progress" or "Replied" or "Closed"))return Results.BadRequest();
                        if(f.Kind=="social" && !SocialDestination.IsValid(body.RootElement.GetProperty("platform").GetString()!, text))
                            return Results.BadRequest(new { error="Enter a valid destination for this platform or leave it blank." });
                        if(f.Kind=="url"&&(!Uri.TryCreate(text,UriKind.Absolute,out var url)||url.Scheme!="https"||!string.IsNullOrEmpty(url.UserInfo)))return Results.BadRequest(new{error="Use an HTTPS URL without credentials."});
                        if(f.Kind=="email"&&!new EmailAddressAttribute().IsValid(text))return Results.BadRequest();
                        if(f.Kind=="phone"&&text.Any(c=>!char.IsDigit(c)&&!"+()- .".Contains(c)))return Results.BadRequest();
                        if(f.Kind=="date"){if(!DateOnly.TryParseExact(text,"yyyy-MM-dd",out var date))return Results.BadRequest();value=db is NpgsqlConnection?date:date.ToDateTime(TimeOnly.MinValue);}
                        else if(f.Kind is "image" or "pdf" or "category") {
                            if(!Guid.TryParse(text,out var reference))return Results.BadRequest();
                            var sql=f.Kind=="category"?"SELECT COUNT(*) FROM dbo.skill_categories WHERE id=@ref":"SELECT COUNT(*) FROM dbo.media_assets WHERE id=@ref AND "+(f.Kind=="pdf"?"mime_type='application/pdf'":"mime_type IN ('image/jpeg','image/png','image/webp')");
                            await using var check=PortfolioDatabase.CreateCommand(db,sql);
                            PortfolioDatabase.AddParam(check,"@ref",DbType.Guid,reference);
                            if(Convert.ToInt32(await check.ExecuteScalarAsync(ct))!=1)return Results.BadRequest(new{error="Invalid media or category reference."});value=reference;
                        } else value=text;
                    }
                }
                PortfolioDatabase.AddParam(cmd,"@"+f.Name,dbType,value);
            }
            var key=id??Guid.NewGuid();
            PortfolioDatabase.AddParam(cmd,"@id",DbType.Guid,key);
            var rawSql=id is null?$"INSERT INTO dbo.{spec.Table}(id,{string.Join(",",spec.Fields.Select(f=>f.Name))}) VALUES(@id,{string.Join(",",spec.Fields.Select(f=>"@"+f.Name))})":$"UPDATE dbo.{spec.Table} SET {string.Join(",",spec.Fields.Select(f=>$"{f.Name}=@{f.Name}"))} WHERE id=@id";
            cmd.CommandText=PortfolioDatabase.AdaptSql(rawSql,db is NpgsqlConnection);
            try {if(await cmd.ExecuteNonQueryAsync(ct)!=1)return Results.NotFound();return Results.Ok(new{id=key});}catch(DbException e)when(PortfolioDatabase.IsUniqueOrForeignKeyViolation(e)){return Results.Conflict(new{error="Duplicate or referenced record. Refresh and try again."});}
        }
    }
    public static async Task<List<Dictionary<string,object?>>> Rows(DbConnection db,string sql,CancellationToken ct) {
        await using var cmd=PortfolioDatabase.CreateCommand(db,sql);await using var reader=await cmd.ExecuteReaderAsync(ct);var rows=new List<Dictionary<string,object?>>();
        while(await reader.ReadAsync(ct)){var row=new Dictionary<string,object?>();for(var i=0;i<reader.FieldCount;i++)row[reader.GetName(i)]=reader.IsDBNull(i)?null:PortfolioDatabase.NormalizeJsonValue(reader.GetValue(i));rows.Add(row);}return rows;
    }
}
