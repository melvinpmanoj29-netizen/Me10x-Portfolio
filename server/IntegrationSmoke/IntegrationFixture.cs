using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Portfolio.Api.Data;
using Portfolio.Api.Integrations;

sealed class IntegrationFixture : IAsyncDisposable
{
    const string Local=@"Server=(localdb)\ME10XPortfolioTest;Integrated Security=true;TrustServerCertificate=true;Pooling=false;";
    readonly string name="ME10XFeature_"+Guid.NewGuid().ToString("N");
    public string Connection=>Local+"Database="+name;
    public static async Task<IntegrationFixture> Create()
    {
        var f=new IntegrationFixture();
        await using var master=new SqlConnection(Local+"Database=master");
        await master.OpenAsync();
        await new SqlCommand($"CREATE DATABASE [{f.name}]",master).ExecuteNonQueryAsync();
        try
        {
            await using var db=new SqlConnection(f.Connection);
            await db.OpenAsync();
            foreach(var path in Directory.GetFiles("server/migrations","*.sql").Order())
                await new SqlCommand(await File.ReadAllTextAsync(path),db).ExecuteNonQueryAsync();
            return f;
        }
        catch { await f.DisposeAsync(); throw; }
    }
    public async ValueTask DisposeAsync()
    {
        await using var master=new SqlConnection(Local+"Database=master");
        await master.OpenAsync();
        await new SqlCommand($"DROP DATABASE [{name}]",master).ExecuteNonQueryAsync();
    }
    static void Check(bool ok,string label) { if(!ok) throw new Exception(label); }

    public static async Task CheckEducation(HttpClient api)
    {
        const string path="/api/admin/education";
        object Entry(decimal? cgpa=null,decimal cgpaScale=10,int? cgpaSemester=null,bool showCgpa=false,bool showCgpaUpdatedDate=false,string status="published")
            => new {qualification="Fixture",institution="Test",status,displayOrder=1,cgpa,cgpaScale,cgpaSemester,showCgpa,showCgpaUpdatedDate};
        async Task<JsonElement> Public()
        {
            using var response=await api.GetAsync("/api/content/education");
            response.EnsureSuccessStatusCode();
            Check(response.Headers.CacheControl?.NoStore==true,"education caching");
            return (await response.Content.ReadFromJsonAsync<JsonElement>())[0];
        }
        static bool Hidden(JsonElement row)=>new[]{"cgpa","cgpa_scale","cgpa_semester","cgpa_updated_at"}
            .All(key=>!row.TryGetProperty(key,out var v)||v.ValueKind==JsonValueKind.Null);

        var created=await api.PostAsJsonAsync(path,new {qualification="Fixture",institution="Test",status="published",displayOrder=1});
        created.EnsureSuccessStatusCode();
        var url=path+"/"+(await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        Check(Hidden(await Public()),"legacy education");
        foreach(var invalid in new[]{Entry(-1),Entry(11),Entry(0,0),Entry(1.111m),Entry(1,2.002m),Entry(1,10,-1),Entry(null,10,2)})
            Check((await api.PutAsJsonAsync(url,invalid)).StatusCode==HttpStatusCode.BadRequest,"grade validation");
        (await api.PutAsJsonAsync(url,Entry(0,10,1,true,true))).EnsureSuccessStatusCode();
        var zero=await Public();
        Check(zero.GetProperty("cgpa").GetDecimal()==0 && zero.GetProperty("cgpa_updated_at").GetDateTime()!=default,"zero");
        (await api.PutAsJsonAsync(url,Entry(3.27m,4,2,true,false))).EnsureSuccessStatusCode();
        var row=await Public();
        Check(row.GetProperty("cgpa").GetDecimal()==3.27m && row.GetProperty("cgpa_scale").GetDecimal()==4 &&
            row.GetProperty("cgpa_semester").GetInt32()==2 && row.GetProperty("cgpa_updated_at").ValueKind==JsonValueKind.Null,"precision");
        var admin=(await api.GetFromJsonAsync<JsonElement>(path))[0];
        var updated=admin.GetProperty("cgpaUpdatedAt").GetDateTime();
        Check(updated>zero.GetProperty("cgpa_updated_at").GetDateTime(),"updated timestamp");
        (await api.PutAsJsonAsync(url,Entry(3.27m,4,2,false,true))).EnsureSuccessStatusCode();
        Check(Hidden(await Public()),"private score");
        var saved=(await api.GetFromJsonAsync<JsonElement>(path))[0];
        Check(saved.GetProperty("cgpa").GetDecimal()==3.27m && saved.GetProperty("cgpaUpdatedAt").GetDateTime()==updated,"private persistence");
        (await api.PutAsJsonAsync(url,Entry())).EnsureSuccessStatusCode();
        Check(Hidden(await Public()) && (await api.GetFromJsonAsync<JsonElement>(path))[0].GetProperty("cgpaUpdatedAt").ValueKind==JsonValueKind.Null,"clear score");
        (await api.PostAsJsonAsync(path,Entry(2,4,2,true,true,"draft"))).EnsureSuccessStatusCode();
        Check((await api.GetFromJsonAsync<JsonElement>("/api/content/education")).GetArrayLength()==1,"draft visibility");
        Console.WriteLine("Education validation, privacy, persistence, timestamps and removal passed.");
    }

    public async Task Verify(HttpClient api,SqlConnection db)
    {
        var ct=CancellationToken.None;
        const string path="/api/admin/manage/integrations";
        Check((await api.PostAsync(path+"/sync",null)).StatusCode==HttpStatusCode.Unauthorized,"sync auth");
        Check((await api.PostAsync(path+"/retry/"+Guid.NewGuid()+"/visitor",null)).StatusCode==HttpStatusCode.Unauthorized,"retry auth");
        Check((await api.GetAsync("/api/github/activity")).StatusCode==HttpStatusCode.NotFound,"hidden");
        var challenge=await api.GetFromJsonAsync<JsonElement>("/api/contact/challenge");
        var token=challenge.GetProperty("token").GetString();
        var body=new {name="A <b>",email="person@example.invalid",description="Message <script> sample",token};
        Check((await api.PostAsJsonAsync("/api/contact",new {body.name,email="a@b.com\r\nBcc:x",body.description,token})).StatusCode==HttpStatusCode.BadRequest,"injection");
        await Task.Delay(2200);
        (await api.PostAsJsonAsync("/api/contact",body)).EnsureSuccessStatusCode();
        Check((await api.PostAsJsonAsync("/api/contact",body)).StatusCode==HttpStatusCode.BadRequest,"challenge replay");
        var again=await api.GetFromJsonAsync<JsonElement>("/api/contact/challenge");
        await Task.Delay(2200);
        (await api.PostAsJsonAsync("/api/contact",new {body.name,body.email,body.description,token=again.GetProperty("token").GetString()})).EnsureSuccessStatusCode();
        Check((int)(await new SqlCommand("SELECT count(*) FROM dbo.contact_messages",db).ExecuteScalarAsync())! ==1,"duplicate enquiry");
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{
            ["ConnectionStrings:Portfolio"]=Connection,["Email:Enabled"]="true",["Email:ApiKey"]="mock",
            ["Email:SenderAddress"]="me@example.invalid",["Email:OwnerAddress"]="owner@example.invalid",
            ["Site:PublicUrl"]="https://example.invalid",["GitHub:Token"]="mock"
        }).Build();
        await using var database=new PortfolioDatabase(config);
        var settings=new MailSettings(config);
        var fake=new MockProvider();
        MailWorker Worker()=>new(database,settings,new Brevo(fake,settings),NullLogger<MailWorker>.Instance);
        Check((int)(await new SqlCommand("SELECT count(*) FROM dbo.enquiry_mail",db).ExecuteScalarAsync())! ==2,"transactional queue");
        await Worker().Process(ct);
        await Worker().Process(ct);
        Check(fake.Mails.Count==2,"two notifications");
        foreach(var mail in fake.Mails)
        {
            var visitor=mail.GetProperty("to")[0].GetProperty("email").GetString()==body.email;
            var html=mail.GetProperty("htmlContent").GetString()!;
            Check(mail.GetProperty("replyTo").GetProperty("email").GetString()==(visitor?settings.Owner:body.email),"reply-to");
            Check(!html.Contains("<script>") && html.Contains("&lt;b&gt;") && html.Contains("Message")==!visitor,"encoding");
        }
        Check((int)(await new SqlCommand("SELECT count(*) FROM dbo.enquiry_mail WHERE state='Retry scheduled'",db).ExecuteScalarAsync())! ==2,"retry");
        await new SqlCommand("UPDATE dbo.enquiry_mail SET due=0,state='Processing'",db).ExecuteNonQueryAsync();
        fake.Status=HttpStatusCode.Created;
        await Task.WhenAll(Worker().Process(ct),Worker().Process(ct));
        await Worker().Process(ct);
        Check(fake.Mails.Count==4,"restart and concurrency");
        fake.Status=HttpStatusCode.BadRequest;
        await new SqlCommand("UPDATE dbo.enquiry_mail SET state='Pending',due=0 WHERE kind='visitor'",db).ExecuteNonQueryAsync();
        await Worker().Process(ct);
        Check((int)(await new SqlCommand("SELECT count(*) FROM dbo.enquiry_mail WHERE state='Failed'",db).ExecuteScalarAsync())! ==1,"permanent rejection");
        fake.Status=HttpStatusCode.OK;
        var sync=new GitHubSync(database,fake,config);
        Check(await sync.Run(false,ct)=="Updated","initial import");
        fake.Status=HttpStatusCode.TooManyRequests;
        Check((await sync.Run(false,ct)).Contains("rate limit"),"rate limit");
        await new SqlCommand("UPDATE dbo.integration_settings SET visible=1",db).ExecuteNonQueryAsync();
        var snapshot=await api.GetFromJsonAsync<JsonElement>("/api/github/activity?period=365days");
        Check(snapshot.GetProperty("stale").GetBoolean() && snapshot.GetProperty("days").GetArrayLength()>0,"cached snapshot");
        fake.Status=HttpStatusCode.OK;
        Check(await sync.Run(true,ct)=="Updated" && await sync.Run(true,ct)=="Busy","resume and cooldown");
        Check(await sync.Run(false,ct)=="Updated","reconciliation");
        var previous=await api.GetFromJsonAsync<JsonElement>("/api/github/activity?year="+(DateTime.UtcNow.Year-1));
        Check(previous.GetProperty("days").GetArrayLength()==31 && previous.GetProperty("stats").GetProperty("missing").GetInt32()==0,"historical upsert");
        Console.WriteLine("Isolated SQL migrations, challenge, enquiry, outbox, provider mocks, sync and history passed.");
    }
}

sealed class MockProvider : HttpMessageHandler,IHttpClientFactory
{
    public HttpStatusCode Status=HttpStatusCode.TooManyRequests;
    public List<JsonElement> Mails=new();
    public HttpClient CreateClient(string name)=>new(this,false);
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
    {
        var input=await request.Content!.ReadFromJsonAsync<JsonElement>(ct);
        if(request.RequestUri!.Host=="api.brevo.com")
        {
            lock(Mails) Mails.Add(input);
            return new(Status);
        }
        if(Status==HttpStatusCode.TooManyRequests) return new(Status);
        var vars=input.GetProperty("variables");
        var login=vars.GetProperty("login").GetString();
        var days=new List<object>();
        if(vars.TryGetProperty("from",out var start))
            for(var d=start.GetDateTime();d<=vars.GetProperty("to").GetDateTime();d=d.AddDays(1))
                days.Add(new {date=d.ToString("yyyy-MM-dd"),contributionCount=1,contributionLevel="FIRST_QUARTILE"});
        var calendar=new {totalContributions=days.Count,weeks=new[]{new {contributionDays=days}}};
        var user=new {id="test",login,createdAt=$"{DateTime.UtcNow.Year-1}-12-01T00:00:00Z",contributionsCollection=new {contributionCalendar=calendar}};
        return new(HttpStatusCode.OK){Content=JsonContent.Create(new {data=new {user}})};
    }
}
