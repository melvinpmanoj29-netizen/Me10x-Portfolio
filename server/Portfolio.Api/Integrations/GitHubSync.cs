using System.Data.Common;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using Npgsql;
using Portfolio.Api.Data;
using static Portfolio.Api.Integrations.Store;

namespace Portfolio.Api.Integrations;

public static class GitHubSyncStage
{
    public const string ConfigValidation = "config-validation";
    public const string DependencyResolution = "dependency-resolution";
    public const string DbConnect = "db-connect";
    public const string LeaseAcquire = "lease-acquire";
    public const string ReadSettings = "read-settings";
    public const string InitImport = "init-import";
    public const string GitHubAuthGraphQl = "github-auth-graphql";
    public const string PersistHistory = "persist-history";
    public const string RecordFailure = "record-failure";
    public const string LeaseRelease = "lease-release";
}

public sealed class GitHubSyncStageException(string stage, Exception inner, bool alreadyLogged = false)
    : Exception(stage, inner)
{
    public string Stage { get; } = stage;
    public bool AlreadyLogged { get; } = alreadyLogged;
}

public sealed record GitHubSyncPreflightResult(bool Ok, string Summary, string? Diagnostic);

public static class GitHubSyncDiagnostics
{
    public static GitHubSyncPreflightResult Preflight(IConfiguration config)
    {
        ArgumentNullException.ThrowIfNull(config);

        var rawConnection = config.GetConnectionString("Portfolio");
        if (string.IsNullOrWhiteSpace(rawConnection))
            rawConnection = config["DATABASE_URL"];

        var hasConnection = !string.IsNullOrWhiteSpace(rawConnection);
        var hasGitHubToken = !string.IsNullOrWhiteSpace(config["GitHub:Token"]);
        var explicitProvider = !string.IsNullOrWhiteSpace(config["Database:Provider"]);
        var provider = PortfolioDatabase.ResolveProvider(config["Database:Provider"], rawConnection);
        var tlsRequired = false;
        Exception? configError = null;

        if (!hasConnection)
        {
            configError = new InvalidOperationException();
        }
        else if (provider == DatabaseProviderKind.PostgreSql)
        {
            try
            {
                var built = PortfolioDatabase.BuildPostgresConnectionString(rawConnection!);
                var csb = new NpgsqlConnectionStringBuilder(built);
                if (string.IsNullOrWhiteSpace(csb.Host))
                {
                    configError = new FormatException();
                }
                else
                {
                    tlsRequired = csb.SslMode >= SslMode.Require;
                }
            }
            catch (Exception ex)
            {
                configError = ex;
            }
        }

        var summary =
            $"[github-sync] preflight: db_configured={hasConnection} provider={provider} " +
            $"provider_configured={explicitProvider} tls_required={tlsRequired} github_token_configured={hasGitHubToken}";

        if (configError is not null)
        {
            return new(false, summary, Format(GitHubSyncStage.ConfigValidation, configError));
        }

        if (!hasGitHubToken)
        {
            return new(false, summary, Format(GitHubSyncStage.ConfigValidation, new InvalidOperationException()));
        }

        return new(true, summary, null);
    }

    public static string Format(string stage, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var effectiveStage = stage;
        var root = exception;
        if (exception is GitHubSyncStageException stageEx)
        {
            effectiveStage = stageEx.Stage;
            if (stageEx.InnerException is not null) root = stageEx.InnerException;
        }

        var safeStage = SanitizeStage(effectiveStage);
        var exceptionType = root.GetType().Name;
        var sb = new StringBuilder();
        sb.Append("stage=").Append(safeStage);
        sb.Append(" exception=").Append(exceptionType);

        var sqlState = FindSqlState(root);
        if (sqlState is not null)
        {
            sb.Append(" sqlstate=").Append(sqlState);
        }

        var httpStatus = FindHttpStatusCode(root);
        if (httpStatus.HasValue)
        {
            sb.Append(" http_status=").Append(httpStatus.Value);
        }

        return sb.ToString();
    }

    public static IReadOnlyList<string> FormatAll(string defaultStage, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        if (exception is AggregateException agg)
        {
            var flattened = agg.Flatten().InnerExceptions;
            var results = new List<string>(flattened.Count);
            foreach (var inner in flattened)
            {
                results.Add(Format(defaultStage, inner));
            }
            return results;
        }

        return [Format(defaultStage, exception)];
    }

    private static string SanitizeStage(string? stage) => stage switch
    {
        GitHubSyncStage.ConfigValidation or
        GitHubSyncStage.DependencyResolution or
        GitHubSyncStage.DbConnect or
        GitHubSyncStage.LeaseAcquire or
        GitHubSyncStage.ReadSettings or
        GitHubSyncStage.InitImport or
        GitHubSyncStage.GitHubAuthGraphQl or
        GitHubSyncStage.PersistHistory or
        GitHubSyncStage.RecordFailure or
        GitHubSyncStage.LeaseRelease => stage,
        _ => GitHubSyncStage.DependencyResolution
    };

    private static string? FindSqlState(Exception ex)
    {
        var current = ex;
        for (var depth = 0; current is not null && depth < 6; depth++, current = current.InnerException)
        {
            if (current is DbException dbEx && IsValidSqlState(dbEx.SqlState))
            {
                return dbEx.SqlState;
            }
        }
        return null;
    }

    private static bool IsValidSqlState(string? sqlState)
    {
        if (string.IsNullOrEmpty(sqlState) || sqlState.Length != 5) return false;
        foreach (var ch in sqlState)
        {
            if (!((ch >= '0' && ch <= '9') || (ch >= 'A' && ch <= 'Z')))
                return false;
        }
        return true;
    }

    private static int? FindHttpStatusCode(Exception ex)
    {
        var current = ex;
        for (var depth = 0; current is not null && depth < 6; depth++, current = current.InnerException)
        {
            if (current is GitHubSync.SyncFailure { HttpStatusCode: { } sfCode } and { HttpStatusCode: >= 100 and <= 599 })
            {
                return sfCode;
            }
            if (current is HttpRequestException { StatusCode: { } httpCode })
            {
                return (int)httpCode;
            }
        }
        return null;
    }
}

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
    internal sealed class SyncFailure(string reason, int? httpStatusCode = null) : Exception(reason)
    {
        public int? HttpStatusCode { get; } = httpStatusCode;
    }

    private async Task<JsonElement> Query(string query, object variables, CancellationToken ct)
    {
        using var request=new HttpRequestMessage(HttpMethod.Post,"https://api.github.com/graphql");
        request.Headers.UserAgent.ParseAdd("ME10X-Portfolio/1.0");
        request.Headers.Authorization=new("Bearer",config["GitHub:Token"]);
        request.Content=JsonContent.Create(new {query,variables});
        using var response=await clients.CreateClient("integrations").SendAsync(request,ct);
        var code = (int)response.StatusCode;
        if (code is 429 or 403) throw new SyncFailure("GitHub access or rate limit", code);
        if (!response.IsSuccessStatusCode) throw new SyncFailure($"GitHub HTTP {code}", code);
        var json=await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        if (json.TryGetProperty("errors",out var errors))
            throw new SyncFailure(errors.ToString().Contains("RATE_LIMIT",StringComparison.OrdinalIgnoreCase)
                ? "GitHub rate limit" : "GitHub query failed", code);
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

    public Task<string> Run(bool manual, CancellationToken ct) => Run(manual, ct, null);

    public async Task<string> Run(bool manual, CancellationToken ct, Action<string>? onDiagnostic)
    {
        if (!Ready)
        {
            onDiagnostic?.Invoke(GitHubSyncDiagnostics.Format(GitHubSyncStage.ConfigValidation, new InvalidOperationException()));
            return "Token unavailable";
        }

        var stage = GitHubSyncStage.DbConnect;
        DbConnection db;
        try
        {
            db = await database.OpenConnectionAsync(ct);
        }
        catch (Exception ex)
        {
            onDiagnostic?.Invoke(GitHubSyncDiagnostics.Format(stage, ex));
            throw new GitHubSyncStageException(stage, ex, alreadyLogged: onDiagnostic is not null);
        }

        await using (db)
        {
            var now = Now;
            var lease = now + 240;

            stage = GitHubSyncStage.LeaseAcquire;
            try
            {
                if (await Write(db, null, ct, """
                    UPDATE dbo.integration_settings SET sync_until=@lease,
                        manual_after=CASE WHEN @manual=1 THEN @after ELSE manual_after END
                    WHERE sync_until<=@now AND (@manual=0 OR manual_after<=@now)
                    """, ("lease", lease), ("manual", manual ? 1 : 0), ("after", now + 600), ("now", now)) != 1)
                    return "Busy";
            }
            catch (Exception ex)
            {
                onDiagnostic?.Invoke(GitHubSyncDiagnostics.Format(stage, ex));
                throw new GitHubSyncStageException(stage, ex, alreadyLogged: onDiagnostic is not null);
            }

            string? outcome = null;
            GitHubSyncStageException? pendingFailure = null;
            GitHubSyncStageException? recordedImportFailure = null;
            var cleanupFailures = new List<GitHubSyncStageException>();

            try
            {
                stage = GitHubSyncStage.ReadSettings;
                await using var get = Sql(db, null, "SELECT username FROM dbo.integration_settings");
                var scalar = await get.ExecuteScalarAsync(ct);
                if (scalar is not string user || string.IsNullOrWhiteSpace(user))
                    throw new InvalidOperationException("No GitHub username configured.");

                stage = GitHubSyncStage.InitImport;
                await Write(db, null, ct, """
                    INSERT INTO dbo.github_import(username) SELECT @u
                    WHERE NOT EXISTS(SELECT 1 FROM dbo.github_import WHERE username=@u)
                    """, ("u", user));

                await using var importCursorCmd = Sql(db, null, "SELECT account_id,next_year,reconcile_after FROM dbo.github_import WHERE username=@u", ("u", user));
                await using var cursorReader = await importCursorCmd.ExecuteReaderAsync(ct);
                if (!await cursorReader.ReadAsync(ct))
                    throw new InvalidOperationException("Import initialization row missing.");
                var storedAccountId = cursorReader.IsDBNull(0) ? null : cursorReader.GetString(0);
                var storedYear = cursorReader.IsDBNull(1) ? (int?)null : cursorReader.GetInt32(1);
                var storedAfter = cursorReader.GetInt64(2);
                await cursorReader.CloseAsync();

                stage = GitHubSyncStage.GitHubAuthGraphQl;
                try
                {
                    await Import(db, user, storedAccountId, storedYear, storedAfter, nextStage => stage = nextStage, ct);
                    outcome = "Updated";
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    var originalStage = stage;
                    onDiagnostic?.Invoke(GitHubSyncDiagnostics.Format(originalStage, ex));
                    var originalErr = new GitHubSyncStageException(originalStage, ex, alreadyLogged: onDiagnostic is not null);
                    var reason = ex is SyncFailure ? ex.Message : "Sync interrupted";

                    try
                    {
                        stage = GitHubSyncStage.RecordFailure;
                        await Write(db, null, ct, "UPDATE dbo.github_import SET failure=@reason WHERE username=@u", ("reason", reason), ("u", user));
                        outcome = reason;
                        recordedImportFailure = originalErr;
                    }
                    catch (Exception recordEx)
                    {
                        onDiagnostic?.Invoke(GitHubSyncDiagnostics.Format(GitHubSyncStage.RecordFailure, recordEx));
                        cleanupFailures.Add(new GitHubSyncStageException(GitHubSyncStage.RecordFailure, recordEx, alreadyLogged: onDiagnostic is not null));
                        pendingFailure = originalErr;
                    }
                }
            }
            catch (Exception ex)
            {
                onDiagnostic?.Invoke(GitHubSyncDiagnostics.Format(stage, ex));
                pendingFailure = new GitHubSyncStageException(stage, ex, alreadyLogged: onDiagnostic is not null);
            }

            try
            {
                stage = GitHubSyncStage.LeaseRelease;
                await Write(db, null, CancellationToken.None, "UPDATE dbo.integration_settings SET sync_until=0 WHERE sync_until=@lease", ("lease", lease));
            }
            catch (Exception leaseEx)
            {
                onDiagnostic?.Invoke(GitHubSyncDiagnostics.Format(GitHubSyncStage.LeaseRelease, leaseEx));
                cleanupFailures.Add(new GitHubSyncStageException(GitHubSyncStage.LeaseRelease, leaseEx, alreadyLogged: onDiagnostic is not null));
                pendingFailure ??= recordedImportFailure;
            }

            if (pendingFailure is not null)
            {
                if (cleanupFailures.Count == 0)
                    ExceptionDispatchInfo.Capture(pendingFailure).Throw();
                var all = new List<Exception>(1 + cleanupFailures.Count) { pendingFailure };
                all.AddRange(cleanupFailures);
                throw new AggregateException(all);
            }

            if (cleanupFailures.Count > 0)
            {
                if (cleanupFailures.Count == 1)
                    ExceptionDispatchInfo.Capture(cleanupFailures[0]).Throw();
                throw new AggregateException(cleanupFailures);
            }

            return outcome!;
        }
    }

    private async Task Import(
        DbConnection db,
        string user,
        string? storedAccountId,
        int? storedYear,
        long storedAfter,
        Action<string> setStage,
        CancellationToken ct)
    {
        setStage(GitHubSyncStage.GitHubAuthGraphQl);
        var profile=await Query("query($login:String!){user(login:$login){id login createdAt url}}",new {login=user},ct);
        var id=profile.GetProperty("id").GetString()!;
        if (!string.Equals(profile.GetProperty("login").GetString(),user,StringComparison.OrdinalIgnoreCase))
            throw new SyncFailure("Account changed");
        if (storedAccountId is not null && storedAccountId!=id) throw new SyncFailure("Account identity changed");
        var joined=DateOnly.FromDateTime(profile.GetProperty("createdAt").GetDateTimeOffset().UtcDateTime);
        var today=DateOnly.FromDateTime(DateTime.UtcNow);
        var year=storedYear ?? today.Year;
        var after=storedAfter;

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

        setStage(GitHubSyncStage.PersistHistory);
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
