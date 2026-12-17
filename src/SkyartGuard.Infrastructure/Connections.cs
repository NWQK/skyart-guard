using MailKit;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;
using MailKit.Security;
using MimeKit;
using SkyartGuard.Core;
namespace SkyartGuard.Infrastructure;

public sealed class GuardConnectionOptions
{
    public string Database { get; set; } = "";
    public bool Demo
    {
        get; set;
    }
    public bool DirectoryAuditEnabled { get; set; } = true;
    public bool InboxRulesEnabled
    {
        get; set;
    }
    public Guid TenantId
    {
        get; set;
    }
    public string ClientId { get; set; } = "";
    public string CertificatePath { get; set; } = "";
    public string CertificatePassword { get; set; } = "";
    public string ResponseClientId { get; set; } = "";
    public string ResponseCertificatePath { get; set; } = "";
    public string ResponseCertificatePassword { get; set; } = "";
    public string SenderMailbox { get; set; } = "";
    public string BackupSmtpHost { get; set; } = "";
    public int BackupSmtpPort { get; set; } = 587;
    public string BackupSmtpUser { get; set; } = "";
    public string BackupSmtpPassword { get; set; } = "";
    public string BackupSender { get; set; } = "";
    public string[] MailboxIds { get; set; } = [];
}
public sealed class GraphFailure(int status, int retryAfter = 0) : Exception($"Microsoft Graph request failed ({status}).")
{
    public int Status { get; } = status; public int RetryAfter { get; } = retryAfter;
}
public sealed class GraphClient : IDisposable
{
    readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(90) };
    readonly TokenCredential? read;
    readonly TokenCredential? response;
    public GraphClient(GuardConnectionOptions options)
    {
        if (options.Demo)
            return;
        if (options.TenantId == Guid.Empty || string.IsNullOrWhiteSpace(options.ClientId) || string.IsNullOrWhiteSpace(options.CertificatePath))
            throw new InvalidOperationException("Graph certificate configuration required.");
        read = Credential(options.TenantId, options.ClientId, options.CertificatePath, options.CertificatePassword);
        if (!string.IsNullOrEmpty(options.ResponseClientId))
            response = Credential(options.TenantId, options.ResponseClientId, options.ResponseCertificatePath, options.ResponseCertificatePassword);
    }
    static TokenCredential Credential(Guid tenant, string client, string path, string password) => new ClientCertificateCredential(tenant.ToString(), client, X509CertificateLoader.LoadPkcs12FromFile(path, password, X509KeyStorageFlags.EphemeralKeySet));
    public async Task ProbeIdentity(bool intervention, CancellationToken ct)
    {
        var credential = intervention ? response : read;
        if (credential == null) throw new InvalidOperationException("Identity not configured.");
        await credential.GetTokenAsync(new TokenRequestContext(["https://graph.microsoft.com/.default"]), ct);
    }
    public async Task<JsonDocument> Send(HttpMethod method, string path, object? body, CancellationToken ct, bool intervention = false)
    {
        var uri = Uri.TryCreate(path, UriKind.Absolute, out var absolute) ? absolute : new Uri("https://graph.microsoft.com/v1.0/" + path.TrimStart('/'));
        if (uri.Scheme != "https" || uri.Host != "graph.microsoft.com" || uri.Port != 443 || !string.IsNullOrEmpty(uri.UserInfo))
            throw new InvalidOperationException("Untrusted Graph pagination URL.");
        var credential = intervention ? response : read;
        if (credential == null)
            throw new InvalidOperationException("Graph identity is not configured.");
        var token = await credential.GetTokenAsync(new TokenRequestContext(["https://graph.microsoft.com/.default"]), ct);
        using var request = new HttpRequestMessage(method, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        if (body != null)
            request.Content = System.Net.Http.Json.JsonContent.Create(body, options: JsonDefaults.Options);
        using var result = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!result.IsSuccessStatusCode)
        {
            int seconds = (int)(result.Headers.RetryAfter?.Delta?.TotalSeconds ?? 0);
            throw new GraphFailure((int)result.StatusCode, seconds);
        }
        if (result.StatusCode == HttpStatusCode.NoContent)
            return JsonDocument.Parse("{}");
        await using var stream = await result.Content.ReadAsStreamAsync(ct);
        return await JsonDocument.ParseAsync(stream, cancellationToken: ct);
    }
    public async Task<IReadOnlyList<JsonElement>> Pages(string path, CancellationToken ct)
    {
        var list = new List<JsonElement>();
        int pages = 0;
        string? next = path;
        while (next != null)
        {
            if (++pages > 10000)
                throw new InvalidOperationException("Graph pagination safety limit; batch not committed.");
            using var doc = await Send(HttpMethod.Get, next, null, ct);
            foreach (var e in doc.RootElement.GetProperty("value").EnumerateArray())
                list.Add(e.Clone());
            next = Text(doc.RootElement, "@odata.nextLink");
        }
        return list;
    }
    public static string? Text(JsonElement e, string key) => e.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;
    public void Dispose() => client.Dispose();
}
public sealed class GraphLogSource(GraphClient graph, GuardConnectionOptions options) : ILogSource
{
    static string? S(JsonElement e, string k) => string.IsNullOrWhiteSpace(GraphClient.Text(e,k)) ? null : GraphClient.Text(e,k);
    public async Task<IReadOnlyList<SignInLog>> Fetch(string stream, DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        if (from >= to)
            throw new ArgumentException("Invalid collection window.");
        string filter = Uri.EscapeDataString($"createdDateTime ge {from:yyyy-MM-ddTHH:mm:ss.fffffffZ} and createdDateTime le {to:yyyy-MM-ddTHH:mm:ss.fffffffZ}");
        if (stream == "signins")
        {
            var events = "signInEventTypes/any(t: t eq 'interactiveUser' or t eq 'nonInteractiveUser')";
            var data = await graph.Pages($"auditLogs/signIns?$top=1000&$filter={filter}%20and%20{Uri.EscapeDataString(events)}", ct);
            return data.Select(e => { e.TryGetProperty("deviceDetail", out var d); e.TryGetProperty("location", out var l); var status = e.GetProperty("status"); return new SignInLog { Id = e.GetProperty("id").GetString()!, TenantId = options.TenantId, UserId = S(e, "userId"), UserName = S(e, "userPrincipalName"), OccurredAt = e.GetProperty("createdDateTime").GetDateTimeOffset().ToUniversalTime(), ErrorCode = status.GetProperty("errorCode").GetInt32(), Ip = S(e, "ipAddress"), DeviceId = d.ValueKind == JsonValueKind.Object ? S(d, "deviceId") : null, DeviceName = d.ValueKind == JsonValueKind.Object ? S(d, "displayName") : null, Country = l.ValueKind == JsonValueKind.Object ? S(l, "countryOrRegion") : null, Application = S(e, "resourceDisplayName"), Risk = S(e, "riskLevelDuringSignIn"), Interactive = !e.TryGetProperty("isInteractive", out var i) || i.GetBoolean() }; }).ToArray();
        }
        if (stream == "directory")
        {
            var query = Uri.EscapeDataString($"activityDateTime ge {from:yyyy-MM-ddTHH:mm:ss.fffffffZ} and activityDateTime le {to:yyyy-MM-ddTHH:mm:ss.fffffffZ}");
            var rows = await graph.Pages($"auditLogs/directoryAudits?$top=100&$filter={query}", ct);
            return rows.Where(e => { var name = S(e, "activityDisplayName") ?? ""; return new[] { "security info", "authentication", "role", "consent", "permission", "credential" }.Any(k => name.Contains(k, StringComparison.OrdinalIgnoreCase)); }).Select(e => { var target = e.TryGetProperty("targetResources", out var ts) && ts.GetArrayLength() > 0 ? ts[0] : default; return new SignInLog { Id = "audit:" + S(e, "id"), TenantId = options.TenantId, UserId = target.ValueKind == JsonValueKind.Object && S(target, "type") == "User" ? S(target, "id") : null, UserName = target.ValueKind == JsonValueKind.Object ? S(target, "userPrincipalName") : null, OccurredAt = e.GetProperty("activityDateTime").GetDateTimeOffset().ToUniversalTime(), ErrorCode = 0, Category = "directoryAudit", Detail = S(e, "activityDisplayName") }; }).ToArray();
        }
        if (stream == "mail")
        {
            var result = new List<SignInLog>();
            foreach (var user in options.MailboxIds)
            {
                if (!Guid.TryParse(user, out _))
                    throw new InvalidOperationException("Mailbox IDs must be Entra object IDs.");
                var rules = await graph.Pages($"users/{user}/mailFolders/inbox/messageRules", ct);
                foreach (var e in rules)
                {
                    if (!e.TryGetProperty("isEnabled", out var enabled) || !enabled.GetBoolean() || !e.TryGetProperty("actions", out var acts))
                        continue;
                    bool forwards = new[] { "forwardTo", "forwardAsAttachmentTo", "redirectTo" }.Any(k => acts.TryGetProperty(k, out var a) && a.GetArrayLength() > 0);
                    if (!forwards)
                        continue;
                    // Content hash makes changed rules observable; source offers no dependable creation timestamp.
                    var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(e.GetRawText())));
                    result.Add(new()
                    {
                        Id = $"inbox:{user}:{S(e, "id")}:{hash}",
                        TenantId = options.TenantId,
                        UserId = user,
                        OccurredAt = to,
                        Category = "mailForwarding",
                        ErrorCode = 0,
                        Detail = S(e, "displayName")
                    });
                }
            }
            return result;
        }
        throw new ArgumentException("Unknown collection stream.");
    }
}
public sealed class DemoLogSource(GuardConnectionOptions options) : ILogSource
{
    public Task<IReadOnlyList<SignInLog>> Fetch(string stream, DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (stream != "signins")
            return Task.FromResult<IReadOnlyList<SignInLog>>([]);
        var logs = new List<SignInLog>();
        var anchor = new DateTimeOffset(to.Year, to.Month, to.Day, to.Hour, to.Minute, 0, TimeSpan.Zero);
        var tenant = options.TenantId;
        for (int u = 1; u <= 4; u++)
        for (int i = 0; i < 12; i++)
        {
            var time = anchor.AddSeconds(-i * 10);
            if (time < from || time > to)
                continue;
            logs.Add(new()
            {
                Id = $"demo:{anchor:yyyyMMddHHmm}:{u}:{i}",
                TenantId = tenant,
                UserId = $"00000000-0000-4000-8000-{u:000000000000}",
                UserName = $"{new[] { "", "eren", "ayse", "finans", "operasyon" }[u]}@example.com",
                OccurredAt = time,
                ErrorCode = i == 0 && u == 1 ? 0 : 50126,
                Ip = "192.0.2.42",
                DeviceId = i == 0 ? "demo-device-1" : null,
                Application = "Office 365 Exchange Online",
                Country = "TR",
                Risk = u == 1 ? "high" : "none"
            });
        }
        return Task.FromResult<IReadOnlyList<SignInLog>>(logs);
    }
}
public sealed class GraphResponder(GraphClient graph, GuardConnectionOptions options) : IResponder
{
    public async Task Execute(string userId, ResponseAction action, CancellationToken ct)
    {
        if (options.Demo)
            throw new InvalidOperationException("Demo mode cannot modify accounts.");
        if (!Guid.TryParse(userId, out _))
            throw new ArgumentException("Invalid user object ID.");
        if (action == ResponseAction.DisableAccount)
        {
            using var disabled = await graph.Send(HttpMethod.Patch, $"users/{userId}", new
            {
                accountEnabled = false
            }, ct, true);
        }
        using var revoked = await graph.Send(HttpMethod.Post, $"users/{userId}/revokeSignInSessions", new
        {
        }, ct, true);
    }
}
public sealed class NotificationSender(GraphClient graph, GuardConnectionOptions options) : INotificationSender
{
    public bool BackupConfigured => !string.IsNullOrEmpty(options.BackupSmtpHost) && !string.IsNullOrEmpty(options.BackupSender);
    public async Task Send(Delivery d, CancellationToken ct)
    {
        if (options.Demo)
            throw new InvalidOperationException("Demo mode does not send external notifications.");
        if (!d.Backup)
        {
            if (string.IsNullOrWhiteSpace(options.SenderMailbox))
                throw new InvalidOperationException("Sender mailbox missing.");
            using var sent = await graph.Send(HttpMethod.Post, $"users/{Uri.EscapeDataString(options.SenderMailbox)}/sendMail", new
            {
                message = new
                {
                    subject = d.Subject,
                    body = new
                    {
                        contentType = "Text",
                        content = d.Body
                    },
                    toRecipients = new[] { new { emailAddress = new { address = d.Recipient } } }
                },
                saveToSentItems = true
            }, ct);
            return;
        }
        if (!BackupConfigured)
            throw new InvalidOperationException("Independent SMTP channel not configured.");
        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(options.BackupSender));
        message.To.Add(MailboxAddress.Parse(d.Recipient));
        message.Subject = d.Subject;
        message.Body = new TextPart("plain") { Text = d.Body };
        using var smtp = new MailKit.Net.Smtp.SmtpClient();
        await smtp.ConnectAsync(options.BackupSmtpHost, options.BackupSmtpPort, options.BackupSmtpPort == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, ct);
        if (!string.IsNullOrEmpty(options.BackupSmtpUser))
            await smtp.AuthenticateAsync(options.BackupSmtpUser, options.BackupSmtpPassword, ct);
        await smtp.SendAsync(message, ct);
        await smtp.DisconnectAsync(true, ct);
    }
}
