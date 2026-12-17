using System.Data.Common;
using System.Text.Json;
using Portfolio.Api.Data;
using static Portfolio.Api.Integrations.Store;

namespace Portfolio.Api.Integrations;

public record ActivityDay(DateOnly Date, int Count, int Level);
public record ActivityStats(long Total, long ThisYear, long Rolling, int Active, int Current, int Longest,
    ActivityDay? Best, int Missing, DateOnly AsOf)
{
    public static ActivityStats Calculate(IReadOnlyDictionary<DateOnly,ActivityDay> days, DateOnly joined, DateOnly today)
    {
        int streak=0, longest=0, active=0, missing=0;
        long total=0, year=0, rolling=0;
        ActivityDay? best=null;
        for (var date=joined; date<=today; date=date.AddDays(1))
        {
            if (!days.TryGetValue(date,out var day)) { missing++; streak=0; continue; }
            if (day.Count==0) { if (date!=today) streak=0; continue; }
            total+=day.Count;
            if (date.Year==today.Year) year+=day.Count;
            if (today.DayNumber-date.DayNumber<365) rolling+=day.Count;
            active++;
            longest=Math.Max(longest,++streak);
            if (best==null || best.Count<day.Count) best=day;
        }
        return new(total,year,rolling,active,streak,longest,best,missing,today);
    }
}

public sealed class GitHubSync(PortfolioDatabase database, IHttpClientFactory clients, IConfiguration config)
{
    public bool Ready => !string.IsNullOrWhiteSpace(config["GitHub:Token"]);
    private sealed class SyncFailure(string reason) : Exception(reason);

    private async Task<JsonElement> Query(string query, object variables, CancellationToken ct)
    {
        using var request=new HttpRequestMessage(HttpMethod.Post,"https://api.github.com/graphql");
        request.Headers.UserAgent.ParseAdd("ME10X-Portfolio/1.0");
        request.Headers.Authorization=new("Bearer",config["GitHub:Token"]);
        request.Content=JsonContent.Create(new {query,variables});
        using var response=await clients.CreateClient("integrations").SendAsync(request,ct);
        if ((int)response.StatusCode is 429 or 403) throw new SyncFailure("GitHub access or rate limit");
        if (!response.IsSuccessStatusCode) throw new SyncFailure($"GitHub HTTP {(int)response.StatusCode}");
        var json=await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        if (json.TryGetProperty("errors",out var errors))
            throw new SyncFailure(errors.ToString().Contains("RATE_LIMIT",StringComparison.OrdinalIgnoreCase)
                ? "GitHub rate limit" : "GitHub query failed");
        return json.GetProperty("data").GetProperty("user");
    }

    public static ActivityDay[] Parse(JsonElement calendar, DateOnly start, DateOnly end)
    {
        string[] levels=["NONE","FIRST_QUARTILE","SECOND_QUARTILE","THIRD_QUARTILE","FOURTH_QUARTILE"];
        var result=new Dictionary<DateOnly,ActivityDay>();
        foreach (var week in calendar.GetProperty("weeks").EnumerateArray())
        foreach (var d in week.GetProperty("contributionDays").EnumerateArray())
        {
            var date=d.GetProperty("date").Deserialize<DateOnly>();
            if (date<start || date>end) continue;
            var level=Array.IndexOf(levels,d.GetProperty("contributionLevel").GetString());
            var count=d.GetProperty("contributionCount").GetInt32();
            if (level<0 || count<0 || !result.TryAdd(date,new(date,count,level))) throw new InvalidDataException();
        }
        if (result.Count!=end.DayNumber-start.DayNumber+1 ||
            result.Values.Sum(x=>x.Count)!=calendar.GetProperty("totalContributions").GetInt32())
            throw new SyncFailure("Incomplete calendar");
        return result.Values.ToArray();
    }

    public async Task<string> Run(bool manual, CancellationToken ct)
    {
        if (!Ready) return "Token unavailable";
        await using var db=await database.OpenConnectionAsync(ct);
        var now=Now;
        var lease=now+240;
        if (await Write(db,null,ct,"""
            UPDATE dbo.integration_settings SET sync_until=@lease,
                manual_after=CASE WHEN @manual=1 THEN @after ELSE manual_after END
            WHERE sync_until<=@now AND (@manual=0 OR manual_after<=@now)
            """,("lease",lease),("manual",manual?1:0),("after",now+600),("now",now))!=1) return "Busy";
        try
        {
            await using var get=Sql(db,null,"SELECT username FROM dbo.integration_settings");
            var user=(string)(await get.ExecuteScalarAsync(ct))!;
            await Write(db,null,ct,"""
                INSERT INTO dbo.github_import(username) SELECT @u
                WHERE NOT EXISTS(SELECT 1 FROM dbo.github_import WHERE username=@u)
                """,("u",user));
            try
            {
                await Import(db,user,ct);
                return "Updated";
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                var reason=ex is SyncFailure ? ex.Message : "Sync interrupted";
                await Write(db,null,ct,"UPDATE dbo.github_import SET failure=@reason WHERE username=@u",("reason",reason),("u",user));
                return reason;
            }
        }
        finally
        {
            await Write(db,null,CancellationToken.None,"UPDATE dbo.integration_settings SET sync_until=0 WHERE sync_until=@lease",("lease",lease));
        }
    }

    private async Task Import(DbConnection db,string user,CancellationToken ct)
    {
        var profile=await Query("query($login:String!){user(login:$login){id login createdAt url}}",new {login=user},ct);
        var id=profile.GetProperty("id").GetString()!;
        if (!string.Equals(profile.GetProperty("login").GetString(),user,StringComparison.OrdinalIgnoreCase))
            throw new SyncFailure("Account changed");
        var joined=DateOnly.FromDateTime(profile.GetProperty("createdAt").GetDateTimeOffset().UtcDateTime);
        var today=DateOnly.FromDateTime(DateTime.UtcNow);
        await using var cmd=Sql(db,null,"SELECT account_id,next_year,reconcile_after FROM dbo.github_import WHERE username=@u",("u",user));
        await using var r=await cmd.ExecuteReaderAsync(ct);
        await r.ReadAsync(ct);
        if (!r.IsDBNull(0) && r.GetString(0)!=id) throw new SyncFailure("Account identity changed");
        var year=r.IsDBNull(1)?today.Year:r.GetInt32(1);
        var after=r.GetInt64(2);
        await r.CloseAsync();

        var from=today.AddDays(-30);
        if (from<joined) from=joined;
        var days=new Dictionary<DateOnly,ActivityDay>();
        async Task Fetch(DateOnly start,DateOnly end)
        {
            var data=await Query("""
                query($login:String!,$from:DateTime!,$to:DateTime!){
                  user(login:$login){id contributionsCollection(from:$from,to:$to){
                    contributionCalendar{totalContributions weeks{contributionDays{date contributionCount contributionLevel}}}
                  }}
                }
                """,new {login=user,from=$"{start:yyyy-MM-dd}T00:00:00Z",to=$"{end:yyyy-MM-dd}T23:59:59Z"},ct);
            if (data.GetProperty("id").GetString()!=id) throw new SyncFailure("Account changed");
            foreach (var d in Parse(data.GetProperty("contributionsCollection").GetProperty("contributionCalendar"),start,end))
                days[d.Date]=d;
        }
        if (after<=Now)
        {
            var start=year==joined.Year?joined:new DateOnly(year,1,1);
            var end=year==today.Year?today:new DateOnly(year,12,31);
            if (end.DayNumber-start.DayNumber>=365)
            {
                await Fetch(start,end.AddDays(-1));
                await Fetch(end,end);
            }
            else await Fetch(start,end);
            year--;
            if (year<joined.Year) { year=today.Year; after=Now+86400; }
        }
        if (!days.ContainsKey(today) || !days.ContainsKey(from)) await Fetch(from,today);

        await using var tx=await db.BeginTransactionAsync(ct);
        foreach (var batch in days.Values.Chunk(200))
            await Upsert(db,tx,user,batch,ct);
        await using var all=Sql(db,tx,"SELECT activity_date,contributions,intensity FROM dbo.github_days WHERE username=@u",("u",user));
        await using var reader=await all.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            var date=reader.GetFieldValue<DateOnly>(0);
            days[date]=new(date,reader.GetInt32(1),reader.GetInt32(2));
        }
        await reader.CloseAsync();
        var stats=ActivityStats.Calculate(days,joined,today);
        await Write(db,tx,ct,"""
            UPDATE dbo.github_import SET account_id=@id,joined_on=@joined,next_year=@year,reconcile_after=@after,
                synced=@now,failure=NULL,stats=@stats WHERE username=@u
            """,("id",id),("joined",joined),("year",year),("after",after),("now",Now),
            ("stats",JsonSerializer.Serialize(stats)),("u",user));
        await tx.CommitAsync(ct);
    }

    private static async Task Upsert(DbConnection db,DbTransaction tx,string user,ActivityDay[] days,CancellationToken ct)
    {
        var values=new List<(string,object?)>{("u",user),("now",Now)};
        for(int i=0;i<days.Length;i++)
        {
            values.Add(($"d{i}",days[i].Date));
            values.Add(($"c{i}",days[i].Count));
            values.Add(($"l{i}",days[i].Level));
        }
        var rows=string.Join(",",days.Select((_,i)=>$"(@u,@d{i},@c{i},@l{i},@now)"));
        var sql=db is Npgsql.NpgsqlConnection ? $"""
            INSERT INTO github_days(username,activity_date,contributions,intensity,synced) VALUES {rows}
            ON CONFLICT(username,activity_date) DO UPDATE SET contributions=excluded.contributions,
                intensity=excluded.intensity,synced=excluded.synced
            """ : $"""
            MERGE dbo.github_days WITH (HOLDLOCK) AS t USING (VALUES {rows}) AS s(u,d,c,l,n)
            ON t.username=s.u AND t.activity_date=s.d
            WHEN MATCHED THEN UPDATE SET contributions=s.c,intensity=s.l,synced=s.n
            WHEN NOT MATCHED THEN INSERT(username,activity_date,contributions,intensity,synced) VALUES(s.u,s.d,s.c,s.l,s.n);
            """;
        await Write(db,tx,ct,sql,values.ToArray());
    }
}
