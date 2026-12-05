using System.Diagnostics;
using MailKit.Security;
using Npgsql;
using SkyartGuard.Core;
using SkyartGuard.Infrastructure;
namespace SkyartGuard.Service;

public sealed class ConnectionDiagnostics(NpgsqlDataSource db, GraphClient graph, GuardConnectionOptions options, INotificationSender sender)
{
    readonly SemaphoreSlim gate = new(1, 1);
    DateTimeOffset nextMail;
    public async Task<IReadOnlyList<ConnectionTest>> Check(CancellationToken ct)
    {
        var list = new List<ConnectionTest>();
        async Task Probe(string name, Func<CancellationToken, Task> run, string success)
        {
            var timer = Stopwatch.StartNew();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            try { await run(timeout.Token); list.Add(new(name, "Passed", success, timer.ElapsedMilliseconds)); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                string detail = ex is GraphFailure g ? $"Graph HTTP {g.Status}. İzinleri ve lisansı kontrol edin." : $"Test tamamlanamadı ({ex.GetType().Name}). Sunucu yapılandırmasını kontrol edin.";
                list.Add(new(name, "Failed", detail, timer.ElapsedMilliseconds));
            }
        }
        await Probe("PostgreSQL", async t => { await using var c = await db.OpenConnectionAsync(t); await using var q = new NpgsqlCommand("SELECT 1", c); await q.ExecuteScalarAsync(t); }, "Bağlantı ve SELECT 1 başarılı. Şema değişikliği yapılmadı.");
        if (options.Demo)
        {
            list.Add(new("Microsoft Graph", "Skipped", "Demo: Microsoft bağlantısı ve gerçek e-posta test edilmez.", 0));
            return list;
        }
        await Probe("Giriş logları", async t => { using var doc = await graph.Send(HttpMethod.Get, "auditLogs/signIns?$top=1&$select=id", null, t); }, "Giriş logları okuma isteği kabul edildi. Kayıt içeriği gösterilmedi.");
        if (options.DirectoryAuditEnabled)
            await Probe("Dizin denetimi", async t => { using var doc = await graph.Send(HttpMethod.Get, "auditLogs/directoryAudits?$top=1&$select=id", null, t); }, "Dizin denetimi okuma isteği kabul edildi.");
        if (!string.IsNullOrEmpty(options.ResponseClientId))
            await Probe("Müdahale kimliği", t => graph.ProbeIdentity(true, t), "Token alınabildi. Müdahale yetkileri ve hesap kapatma işlemi test edilmedi.");
        else list.Add(new("Müdahale kimliği", "Skipped", "Ayrı müdahale kimliği yapılandırılmamış.", 0));
        list.Add(new("Microsoft mail", string.IsNullOrEmpty(options.SenderMailbox) ? "Skipped" : "Unverified", "Gönderim yetkisini doğrulamak için aşağıdaki test e-postası düğmesini kullanın.", 0));
        if (sender.BackupConfigured)
            await Probe("Yedek SMTP", async t =>
            {
                using var smtp = new MailKit.Net.Smtp.SmtpClient();
                await smtp.ConnectAsync(options.BackupSmtpHost, options.BackupSmtpPort, options.BackupSmtpPort == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, t);
                if (!string.IsNullOrEmpty(options.BackupSmtpUser)) await smtp.AuthenticateAsync(options.BackupSmtpUser, options.BackupSmtpPassword, t);
                await smtp.NoOpAsync(t);
                await smtp.DisconnectAsync(true, t);
            }, "TLS bağlantısı ve yapılandırılmışsa kimlik doğrulama başarılı; e-posta gönderilmedi.");
        else list.Add(new("Yedek SMTP", "Skipped", "Yedek kanal yapılandırılmamış.", 0));
        return list;
    }
    public async Task TestMail(string recipient, bool backup, CancellationToken ct)
    {
        OperationPolicy.Emails([recipient]);
        if (options.Demo) throw new ArgumentException("Demo modunda gerçek e-posta gönderilmez.");
        if (backup && !sender.BackupConfigured || !backup && string.IsNullOrEmpty(options.SenderMailbox)) throw new ArgumentException("Seçilen mail kanalı yapılandırılmamış.");
        await gate.WaitAsync(ct);
        try
        {
            if (DateTimeOffset.UtcNow < nextMail) throw new ArgumentException("Test e-postaları arasında en az 30 saniye bekleyin.");
            nextMail = DateTimeOffset.UtcNow.AddSeconds(30);
            await sender.Send(new(Guid.NewGuid(), Guid.Empty, recipient, backup, "Skyart Guard · Bağlantı testi", "Bu ileti yönetici tarafından bağlantı test merkezinden gönderilmiştir. Güvenlik olayı veya hesap bilgisi içermez.", 0, DateTimeOffset.UtcNow), ct);
        }
        finally { gate.Release(); }
    }
}
