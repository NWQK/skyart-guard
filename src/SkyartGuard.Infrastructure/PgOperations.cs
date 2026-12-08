using Npgsql;
using SkyartGuard.Core;
namespace SkyartGuard.Infrastructure;

public sealed partial class PgStore
{
    static async Task Enqueue(NpgsqlConnection c, NpgsqlTransaction t, ScheduledMessage m, CancellationToken ct)
    {
        await using var q = Command(c, """
            WITH reserved AS (
                INSERT INTO dispatch_keys(event_key,recipient,backup) VALUES(@key,@r,@b)
                ON CONFLICT DO NOTHING RETURNING event_key
            )
            INSERT INTO outbox(id,incident_id,recipient,backup,subject,body,event_key)
            SELECT @id,@incident,@r,@b,@s,@body,@key FROM reserved
            """, t, ("key", m.Key), ("r", m.Recipient.ToLowerInvariant()), ("b", m.Backup), ("id", Guid.NewGuid()), ("incident", Guid.Empty), ("s", m.Subject), ("body", m.Body));
        await q.ExecuteNonQueryAsync(ct);
    }
    public async Task AssignIncident(Guid id, Assignment assignment, string actor, CancellationToken ct)
    {
        if (assignment.Assignee != null) OperationPolicy.Emails([assignment.Assignee]);
        if (assignment.DueAt != null && assignment.Assignee == null) throw new ArgumentException("Son tarih için sorumlu belirtin.");
        await using var c = await source.OpenConnectionAsync(ct);
        await using var t = await c.BeginTransactionAsync(ct);
        await using var q = Command(c, "SELECT payload::text FROM incidents WHERE id=@id FOR UPDATE", t, ("id", id));
        if (await q.ExecuteScalarAsync(ct) is not string json) throw new KeyNotFoundException();
        var i = Read<Incident>(json) with { Assignee = assignment.Assignee, DueAt = assignment.DueAt?.ToUniversalTime(), AssignedAt = DateTimeOffset.UtcNow };
        await using (var u = Command(c, "UPDATE incidents SET payload=@p::jsonb WHERE id=@id", t, ("p", Json(i)), ("id", id))) await u.ExecuteNonQueryAsync(ct);
        await using (var cancel = Command(c, "UPDATE outbox SET status='Cancelled' WHERE status='Pending' AND (event_key LIKE @a OR event_key LIKE @o)", t, ("a", $"assignment:{id}:%"), ("o", $"overdue:{id}:%"))) await cancel.ExecuteNonQueryAsync(ct);
        if (i.Assignee != null)
            await Enqueue(c, t, new($"assignment:{id}:{i.AssignedAt:O}", i.Assignee, false, "Skyart Guard · Olay ataması", $"{id} numaralı olayın sorumlusu olarak atandınız. Son tarih (UTC): {i.DueAt:O}. Yetkili şirket panelinden inceleyin. Bu e-posta panel erişim yetkisi vermez."), ct);
        await AddAudit(c, t, actor, "incident.assign", id.ToString(), $"Assignee={i.Assignee}; due={i.DueAt:O}", ct);
        await t.CommitAsync(ct);
    }
    public async Task<IReadOnlyList<LicenseRenewal>> Renewals(CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var q = Command(c, "SELECT schedule_id,period,at,actor FROM license_renewals ORDER BY period DESC LIMIT 1200");
        await using var r = await q.ExecuteReaderAsync(ct);
        var list = new List<LicenseRenewal>();
        while (await r.ReadAsync(ct)) list.Add(new(r.GetGuid(0), r.GetString(1), r.GetFieldValue<DateTimeOffset>(2), r.GetString(3)));
        return list;
    }
    public async Task MarkRenewed(Guid scheduleId, string period, string actor, CancellationToken ct)
    {
        if (!DateTime.TryParseExact(period, "yyyy-MM", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var month)) throw new ArgumentException("Dönem YYYY-AA biçiminde olmalı.");
        var local = OperationPolicy.Local(DateTimeOffset.UtcNow);
        if (month < new DateTime(local.Year, local.Month, 1).AddMonths(-1) || month > new DateTime(local.Year, local.Month, 1).AddMonths(1)) throw new ArgumentException("Önceki, mevcut veya sonraki ayı seçin.");
        await using var c = await source.OpenConnectionAsync(ct);
        await using var t = await c.BeginTransactionAsync(ct);
        await using (var l = Command(c, "SELECT pg_advisory_xact_lock(8192323)", t)) await l.ExecuteNonQueryAsync(ct);
        await using (var q = Command(c, "SELECT payload::text FROM configuration WHERE id=1", t))
        {
            if (await q.ExecuteScalarAsync(ct) is not string s || !Read<MonitorSettings>(s).Licenses.Any(l => l.Id == scheduleId)) throw new KeyNotFoundException();
        }
        await using (var q = Command(c, "INSERT INTO license_renewals VALUES(@id,@p,now(),@actor) ON CONFLICT DO NOTHING", t, ("id", scheduleId), ("p", period), ("actor", actor))) await q.ExecuteNonQueryAsync(ct);
        await using (var q = Command(c, "UPDATE outbox SET status='Cancelled' WHERE status IN ('Pending','Paused') AND event_key LIKE @prefix", t, ("prefix", $"license:{scheduleId}:{period}:%"))) await q.ExecuteNonQueryAsync(ct);
        await AddAudit(c, t, actor, "license.renewed", scheduleId.ToString(), period + "; manual declaration, not partner verification", ct);
        await t.CommitAsync(ct);
    }
    public async Task Schedule(DateTimeOffset now, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var t = await c.BeginTransactionAsync(ct);
        await using (var l = Command(c, "SELECT pg_advisory_xact_lock(8192323)", t)) await l.ExecuteNonQueryAsync(ct);
        MonitorSettings settings;
        await using (var q = Command(c, "SELECT payload::text FROM configuration WHERE id=1", t)) settings = Read<MonitorSettings>((string)(await q.ExecuteScalarAsync(ct))!);
        foreach (var s in settings.Licenses.Where(x => settings.LicenseMonitoringEnabled && x.Enabled))
        foreach (var due in OperationPolicy.LicenseDue(s, now))
        {
            await using var q = Command(c, "SELECT 1 FROM license_renewals WHERE schedule_id=@id AND period=@p", t, ("id", s.Id), ("p", due.Period));
            if (await q.ExecuteScalarAsync(ct) != null) continue;
            if (due.Threshold == 5)
            {
                await using var cancel = Command(c, "UPDATE outbox SET status='Cancelled' WHERE status IN ('Pending','Paused') AND event_key=@key", t, ("key", $"license:{s.Id}:{due.Period}:7"));
                await cancel.ExecuteNonQueryAsync(ct);
            }
            await using (var resume = Command(c, "UPDATE outbox SET status='Pending',updated_at=now() WHERE status='Paused' AND event_key=@key", t, ("key", $"license:{s.Id}:{due.Period}:{due.Threshold}"))) await resume.ExecuteNonQueryAsync(ct);
            int days = (due.Date - OperationPolicy.Local(now).Date).Days;
            foreach (var recipient in s.Recipients.Distinct(StringComparer.OrdinalIgnoreCase))
                await Enqueue(c, t, new($"license:{s.Id}:{due.Period}:{due.Threshold}", recipient, s.Backup, $"Skyart Guard · {s.Name} yenileme hatırlatması", $"{s.Name} için girilen aylık yenileme tarihi: {due.Date:dd.MM.yyyy}. Kalan süre: {days} gün. Partnerinizle yenilemeyi kontrol edin. Tarih elle tanımlanmıştır; ödeme veya gerçek lisans süresi Microsoft üzerinden doğrulanmamıştır."), ct);
        }
        foreach (var s in settings.Digests.Where(x => x.Enabled))
        {
            var window = OperationPolicy.DigestWindow(s, now);
            string key = $"digest:{s.Id}:{window.Key}";
            bool needed = false;
            foreach (var recipient in s.Recipients.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                await using var exists = Command(c, "SELECT 1 FROM dispatch_keys WHERE event_key=@key AND recipient=@r AND backup=@b", t, ("key", key), ("r", recipient.ToLowerInvariant()), ("b", s.Backup));
                if (await exists.ExecuteScalarAsync(ct) == null) needed = true;
            }
            if (!needed) continue;
            await using (var cancel = Command(c, "UPDATE outbox SET status='Cancelled' WHERE status IN ('Pending','Paused') AND event_key LIKE @prefix AND event_key<>@key", t, ("prefix", $"digest:{s.Id}:%"), ("key", key))) await cancel.ExecuteNonQueryAsync(ct);
            var items = new List<Incident>();
            await using (var q = Command(c, "SELECT payload::text FROM incidents WHERE last_seen>=@from AND last_seen<@to", t, ("from", window.From), ("to", window.To)))
            await using (var r = await q.ExecuteReaderAsync(ct))
                while (await r.ReadAsync(ct))
                {
                    var i = Read<Incident>(r.GetString(0));
                    if (OperationPolicy.InDigest(i, s, window.From, window.To)) items.Add(i);
                }
            var priority = items.OrderByDescending(i => i.Severity).Take(10);
            string body = $"{s.Name}\nAralık (Türkiye): {OperationPolicy.Local(window.From):dd.MM.yyyy HH:mm} – {OperationPolicy.Local(window.To):dd.MM.yyyy HH:mm}\nBu aralıkta son kez görülen olay: {items.Count}\nAçık / inceleniyor: {items.Count(i => i.Status is IncidentStatus.Open or IncidentStatus.Investigating)}\nKritik: {items.Count(i => i.Severity == Severity.Critical)}\n";
            // Backup summaries never contain account names or evidence.
            if (!s.Backup) body += string.Join("\n", priority.Select(i => $"{i.Severity} · {i.RuleName} · {i.Id}"));
            body += "\nHesap ve olay kapsamı bu özetin panel ayarlarına göre sınırlandırılmıştır. Ayrıntılar için yetkili şirket paneline giriş yapın.";
            foreach (var recipient in s.Recipients.Distinct(StringComparer.OrdinalIgnoreCase))
                await Enqueue(c, t, new($"digest:{s.Id}:{window.Key}", recipient, s.Backup, $"Skyart Guard · {(s.Weekly ? "Haftalık" : "Günlük")} yönetici özeti", body), ct);
        }
        var overdue = new List<Incident>();
        await using (var q = Command(c, "SELECT payload::text FROM incidents WHERE status IN ('Open','Investigating') AND payload->>'dueAt' IS NOT NULL", t))
        await using (var r = await q.ExecuteReaderAsync(ct))
            while (await r.ReadAsync(ct))
            {
                var i = Read<Incident>(r.GetString(0));
                if (i.DueAt <= now && i.Assignee != null) overdue.Add(i);
            }
        foreach (var i in overdue)
        foreach (var recipient in settings.EscalationRecipients.Distinct(StringComparer.OrdinalIgnoreCase))
            await Enqueue(c, t, new($"overdue:{i.Id}:{i.AssignedAt:O}", recipient, settings.EscalationBackup, "Skyart Guard · Olay inceleme süresi aşıldı", $"{i.Id} numaralı olayın inceleme süresi doldu. Ayrıntılar için yetkili şirket paneline giriş yapın."), ct);
        await t.CommitAsync(ct);
    }
}
