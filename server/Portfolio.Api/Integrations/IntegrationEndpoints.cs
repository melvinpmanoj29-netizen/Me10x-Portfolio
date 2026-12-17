using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Antiforgery;
using Portfolio.Api.Admin;
using Portfolio.Api.Data;
using static Portfolio.Api.Integrations.Store;

namespace Portfolio.Api.Integrations;

public static class IntegrationEndpoints
{
    public record Options(string Username,string Heading,string Summary,int Display_Order,bool Visible,bool Visitor,bool Owner_Mail);

    public static void MapIntegrations(this WebApplication app)
    {
        app.MapGet("/api/github/activity",Activity);
        var admin=app.MapGroup("/api/admin/manage/integrations").RequireAuthorization(p=>p.RequireRole("Admin"));
        admin.AddEndpointFilter(async (ctx,next) => {
            if (!HttpMethods.IsGet(ctx.HttpContext.Request.Method) &&
                !await ctx.HttpContext.RequestServices.GetRequiredService<IAntiforgery>().IsRequestValidAsync(ctx.HttpContext))
                return Results.BadRequest();
            return await next(ctx);
        });
        admin.MapGet("",async (PortfolioDatabase database,MailSettings mail,GitHubSync github,CancellationToken ct)=>{
            await using var db=await database.OpenConnectionAsync(ct);
            var rows=await ManagedContentEndpoints.Rows(db,"""
                SELECT s.id,s.username,s.visible,s.heading,s.summary,s.display_order,s.visitor,s.owner_mail,s.sync_until,
                    g.synced,g.failure,g.joined_on,g.next_year,g.reconcile_after
                FROM dbo.integration_settings s LEFT JOIN dbo.github_import g ON s.username=g.username
                """,ct);
            rows[0]["mailReady"]=mail.Ready;
            rows[0]["githubReady"]=github.Ready;
            rows[0]["visitorAllowed"]=mail.Visitor;
            rows[0]["ownerAllowed"]=mail.Notify;
            return Results.Ok(rows);
        });
        admin.MapPost("",async (Options input,PortfolioDatabase database,MailWorker worker,CancellationToken ct)=>{
            if (input.Username is not {Length:>0 and <=39} ||
                !Regex.IsMatch(input.Username,@"\A[a-zA-Z0-9]+(?:-[a-zA-Z0-9]+)*\z") ||
                string.IsNullOrWhiteSpace(input.Heading) || input.Heading.Length>200 || input.Summary is not {Length:<=500})
                return Results.BadRequest(new {error="Check GitHub username, heading and description."});
            await using var db=await database.OpenConnectionAsync(ct);
            await Write(db,null,ct,"""
                UPDATE dbo.integration_settings SET username=@u,visible=@v,heading=@h,summary=@s,
                    display_order=@o,visitor=@visitor,owner_mail=@owner WHERE id=1
                """,("u",input.Username.ToLowerInvariant()),("v",input.Visible),("h",input.Heading.Trim()),
                ("s",input.Summary),("o",input.Display_Order),("visitor",input.Visitor),("owner",input.Owner_Mail));
            worker.Signal();
            return Results.NoContent();
        });
        admin.MapPost("/sync",async (GitHubSync github,CancellationToken ct)=>{
            var result=await github.Run(true,ct);
            return result=="Updated"? Results.NoContent() : Results.Json(new {error=result=="Busy"?
                "Sync in progress or requested within the last ten minutes.":result},statusCode:result=="Busy"?429:503);
        });
        admin.MapPost("/retry/{id:guid}/{kind}",async (Guid id,string kind,PortfolioDatabase database,MailWorker worker,MailSettings mail,CancellationToken ct)=>{
            if (!mail.Ready || kind is not ("owner" or "visitor") || !(kind=="visitor"?mail.Visitor:mail.Notify))
                return Results.BadRequest(new {error="Check email settings."});
            await using var db=await database.OpenConnectionAsync(ct);
            if (await Write(db,null,ct,"""
                UPDATE dbo.enquiry_mail SET state='Pending',attempts=0,due=0,failure=NULL
                WHERE enquiry_id=@id AND kind=@kind AND state='Failed'
                AND EXISTS(SELECT 1 FROM dbo.integration_settings WHERE
                  (@kind='visitor' AND visitor=@on) OR (@kind='owner' AND owner_mail=@on))
                """,("id",id),("kind",kind),("on",true))!=1)
                return Results.Conflict(new {error="Refresh the enquiry and check notification settings."});
            worker.Signal();
            return Results.NoContent();
        });
    }

    private static async Task<IResult> Activity(HttpContext context,PortfolioDatabase database,int? year,string? period,CancellationToken ct)
    {
        var today=DateOnly.FromDateTime(DateTime.UtcNow);
        if (period!=null && (period!="365days" || year!=null) || year<2008 || year>today.Year)
            return Results.BadRequest();
        await using var db=await database.OpenConnectionAsync(ct);
        await using var cmd=Sql(db,null,"""
            SELECT s.username,g.joined_on,g.synced,g.stats,g.failure
            FROM dbo.integration_settings s LEFT JOIN dbo.github_import g ON g.username=s.username WHERE visible=1
            """);
        await using var r=await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) return Results.NotFound();
        var username=r.GetString(0);
        if (r.IsDBNull(2)) return Results.Ok(new {username,waiting=true});
        var joined=r.GetFieldValue<DateOnly>(1);
        if (year<joined.Year) return Results.BadRequest();
        var synced=r.GetInt64(2);
        var stats=JsonSerializer.Deserialize<ActivityStats>(r.GetString(3));
        var stale=!r.IsDBNull(4) || synced<Now-7200;
        await r.CloseAsync();
        var start=period==null?new DateOnly(year??today.Year,1,1):today.AddDays(-364);
        var end=year<today.Year?new DateOnly(year.Value,12,31):today;
        await using var range=Sql(db,null,"""
            SELECT activity_date,contributions,intensity FROM dbo.github_days
            WHERE username=@u AND activity_date BETWEEN @start AND @end ORDER BY activity_date
            """,("u",username),("start",start),("end",end));
        var days=new List<ActivityDay>();
        await using var reader=await range.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct)) days.Add(new(reader.GetFieldValue<DateOnly>(0),reader.GetInt32(1),reader.GetInt32(2)));
        context.Response.Headers.CacheControl="public, max-age=120, stale-if-error=3600";
        return Results.Ok(new {username,joined,synced,stats,stale,start,end,today,days});
    }
}
