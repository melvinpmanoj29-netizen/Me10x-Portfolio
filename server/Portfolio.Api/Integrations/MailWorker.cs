using System.Data.Common;
using Portfolio.Api.Data;
using static Portfolio.Api.Integrations.Store;

namespace Portfolio.Api.Integrations;

public sealed class MailWorker(PortfolioDatabase database, MailSettings settings, IEmailSender sender,
    ILogger<MailWorker> log) : BackgroundService
{
    private readonly SemaphoreSlim wake = new(0,1);
    public void Signal()
    {
        try { wake.Release(); } catch (SemaphoreFullException) { }
    }

    public async Task Queue(DbConnection db, DbTransaction tx, Guid id, CancellationToken ct)
    {
        if (!settings.Ready) return;
        await Write(db,tx,ct,"""
            INSERT INTO dbo.enquiry_mail(enquiry_id,kind)
            SELECT @id,'owner' FROM dbo.integration_settings WHERE owner_mail=@on AND @notify=@on
            UNION ALL
            SELECT @id,'visitor' FROM dbo.integration_settings WHERE visitor=@on AND @visitor=@on
            AND (SELECT count(*) FROM dbo.contact_messages WHERE lower(email) =
                (SELECT lower(email) FROM dbo.contact_messages WHERE id=@id)
                AND created_at >= DATEADD(minute,-15,SYSUTCDATETIME())) <= 2
            """, ("id",id),("on",true),("notify",settings.Notify),("visitor",settings.Visitor));
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!settings.Ready || !database.IsConfigured)
        {
            if (settings.Enabled) log.LogWarning("Enquiry email paused. Check backend settings.");
            return;
        }
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var delay = await Process(ct);
                if (delay > 0) await wake.WaitAsync(TimeSpan.FromSeconds(delay),ct);
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                log.LogWarning("Notification queue temporarily unavailable.");
                await Task.Delay(TimeSpan.FromMinutes(1),ct);
            }
        }
    }

    public async Task<long> Process(CancellationToken ct)
    {
        await using var db = await database.OpenConnectionAsync(ct);
        await using var select = Sql(db,null,"""
            SELECT q.enquiry_id,q.kind,q.attempts,q.due,m.name,m.email,
              CASE WHEN EXISTS(SELECT 1 FROM dbo.services WHERE status='published' AND title=m.service)
                   OR q.kind='owner' THEN m.service END,
              m.description,m.budget,m.deadline,m.created_at
            FROM dbo.enquiry_mail q JOIN dbo.contact_messages m ON m.id=q.enquiry_id
            CROSS JOIN dbo.integration_settings s
            WHERE q.state IN ('Pending','Processing','Retry scheduled')
              AND ((q.kind='owner' AND s.owner_mail=@on AND @notify=@on)
                OR (q.kind='visitor' AND s.visitor=@on AND @visitor=@on))
            ORDER BY q.due,q.kind
            """,("on",true),("notify",settings.Notify),("visitor",settings.Visitor));
        await using var r = await select.ExecuteReaderAsync(System.Data.CommandBehavior.SingleRow,ct);
        if (!await r.ReadAsync(ct)) return 600;
        var due = r.GetInt64(3);
        var now = Now;
        if (due > now) return Math.Min(600,due-now);
        var id = r.GetGuid(0);
        var kind = r.GetString(1);
        var attempt = r.GetInt32(2)+1;
        var enquiry = new Enquiry(id,r.GetString(4),r.GetString(5),r[6].ToString()!,r.GetString(7),
            r[8].ToString()!,r.IsDBNull(9) ? "" : r.GetDateTime(9).ToString("yyyy-MM-dd"),r.GetDateTime(10));
        await r.CloseAsync();
        if (await Write(db,null,ct,"""
            UPDATE dbo.enquiry_mail SET state='Processing',attempts=attempts+1,attempted=@now,due=@lease
            WHERE enquiry_id=@id AND kind=@kind AND due<=@now AND attempts=@previous
            AND state IN ('Pending','Processing','Retry scheduled')
            """,("now",now),("lease",now+120),("id",id),("kind",kind),("previous",attempt-1)) != 1) return 0;
        var result = attempt > settings.Retries+1 ? new SendResult("Interrupted attempt limit") :
            await sender.Send(settings.Compose(enquiry,kind=="visitor"),ct);
        var retry = result.Temporary && attempt <= settings.Retries;
        var state = result.Failure == null ? "Accepted" : retry ? "Retry scheduled" : "Failed";
        await Write(db,null,ct,"""
            UPDATE dbo.enquiry_mail SET state=@state,due=@due,failure=@failure
            WHERE enquiry_id=@id AND kind=@kind AND state='Processing' AND attempted=@now
            """,("state",state),("due",Now+Math.Max(result.Wait,30L << (attempt-1))),
            ("failure",result.Failure),("id",id),("kind",kind),("now",now));
        return 0;
    }
}
