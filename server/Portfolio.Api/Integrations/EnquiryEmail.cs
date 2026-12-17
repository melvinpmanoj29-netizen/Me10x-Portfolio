using System.Net;
using System.Net.Mail;

namespace Portfolio.Api.Integrations;

public sealed record Enquiry(Guid Id, string Name, string Email, string Service, string Message,
    string Budget, string Deadline, DateTime Created);
public sealed record Letter(string Recipient, string ReplyTo, string Subject, string Text, string Html);
public sealed record SendResult(string? Failure = null, bool Temporary = false, long Wait = 0);
public interface IEmailSender
{
    Task<SendResult> Send(Letter letter, CancellationToken ct);
}

public sealed class MailSettings(IConfiguration config)
{
    public string Sender => config["Email:SenderAddress"] ?? "";
    public string Owner => config["Email:OwnerAddress"] ?? "";
    public string Name => config["Email:SenderName"] ?? "ME10X";
    public string Site => (config["Site:PublicUrl"] ?? "").TrimEnd('/');
    public string Key => config["Email:ApiKey"] ?? "";
    public int Retries => int.TryParse(config["Email:MaxRetryAttempts"], out var n) ? Math.Clamp(n,0,6) : 3;
    public bool Visitor => !string.Equals(config["Email:SendAcknowledgement"], "false", StringComparison.OrdinalIgnoreCase);
    public bool Notify => !string.Equals(config["Email:SendOwnerNotification"], "false", StringComparison.OrdinalIgnoreCase);
    public bool Enabled => bool.TryParse(config["Email:Enabled"],out var b) && b;
    public bool Ready => Enabled && (config["Email:Provider"] ?? "Brevo") == "Brevo" &&
        Valid(Sender) && Valid(Owner) && !string.IsNullOrWhiteSpace(Key) && !Key.Any(char.IsControl) &&
        !string.IsNullOrWhiteSpace(Name) && !Name.Any(char.IsControl) && Uri.TryCreate(Site, UriKind.Absolute, out var uri) &&
        (uri.Scheme == "https" || uri.IsLoopback && uri.Scheme == "http") && uri.UserInfo == "" && uri.AbsolutePath == "/" && uri.Query == "" && uri.Fragment == "";
    public static bool Valid(string? email) => email is { Length: > 3 and <= 254 } &&
        !email.Any(char.IsControl) && MailAddress.TryCreate(email,out var address) &&
        address.Address == email && address.Host.Contains('.');

    public Letter Compose(Enquiry e, bool visitor)
    {
        var service = string.Concat(e.Service.Where(c => !char.IsControl(c))).Trim();
        var preview = string.Join(' ', e.Message.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (preview.Length > 160) preview = preview[..160] + "…";
        var reference = $"ME10X-{e.Id:N}";
        var subject = visitor ? "Thank you for your enquiry | ME10X" : "New portfolio enquiry" +
            (service.Length > 0 ? " — " + service : "");
        var body = visitor
            ? $"Hi {e.Name},\n\nThank you for reaching out. I’ve received your enquiry{(service.Length > 0 ? " about " + service : "")} and will review your requirements and get back to you.\n\nReference {reference}\n\nBest regards,\nMelvin P Manoj\nME10X · {Owner}"
            : $"{service}\n{preview}\n\n{reference}\n{e.Created:yyyy-MM-dd HH:mm} UTC\nFrom {e.Name} <{e.Email}>\nBudget {e.Budget}\nDeadline {e.Deadline}\n\nFull message\n{e.Message}";
        var link = Site + (visitor ? "/" : "/admin/enquiries");
        var action = visitor ? "Visit portfolio" : "Manage enquiries";
        var html = $"""
            <!doctype html><html lang="en"><meta name="viewport" content="width=device-width,initial-scale=1">
            <body style="margin:0;background:#090909;color:#faf7ef;font:16px/1.65 Arial,sans-serif">
            <div style="max-width:560px;margin:auto;background:#151412;padding:28px;border-top:3px solid #cda966">
            <strong style="color:#e1be7d;letter-spacing:4px">ME10X</strong>
            <p style="overflow-wrap:anywhere">{WebUtility.HtmlEncode(body).Replace("\n","<br>")}</p>
            <a style="display:inline-block;background:#dfbc7b;color:#151310;padding:10px 16px" href="{WebUtility.HtmlEncode(link)}">{action}</a>
            </div></body></html>
            """;
        return new(visitor ? e.Email : Owner, visitor ? Owner : e.Email, subject, body + "\n\n" + link, html);
    }
}

public sealed class Brevo(IHttpClientFactory clients, MailSettings settings) : IEmailSender
{
    public async Task<SendResult> Send(Letter letter, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post,"https://api.brevo.com/v3/smtp/email");
        request.Headers.Add("api-key", settings.Key);
        request.Content = JsonContent.Create(new {
            sender = new { email = settings.Sender, name = settings.Name },
            to = new[] { new { email = letter.Recipient } }, replyTo = new { email = letter.ReplyTo },
            subject = letter.Subject, htmlContent = letter.Html, textContent = letter.Text
        });
        try
        {
            using var response = await clients.CreateClient("integrations").SendAsync(request,ct);
            if (response.IsSuccessStatusCode) return new();
            var code = (int)response.StatusCode;
            var retry = response.Headers.RetryAfter;
            var delay = retry?.Delta ?? (retry?.Date - DateTimeOffset.UtcNow);
            return new($"Provider HTTP {code}", code is 408 or 429 or >= 500, (long)Math.Ceiling(delay?.TotalSeconds ?? 0));
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or OperationCanceledException)
        {
            return new("Provider unavailable",true);
        }
    }
}
