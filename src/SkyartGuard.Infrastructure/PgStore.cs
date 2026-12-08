using System.Data;
using System.Text.Json;
using Npgsql;
using NpgsqlTypes;
using SkyartGuard.Core;
namespace SkyartGuard.Infrastructure;

public sealed partial class PgStore(NpgsqlDataSource source) : IStore
{
    static string Json<T>(T value) => JsonSerializer.Serialize(value, JsonDefaults.Options);
    static T Read<T>(string text) => JsonSerializer.Deserialize<T>(text, JsonDefaults.Options)!;
    static NpgsqlCommand Command(NpgsqlConnection c, string sql, NpgsqlTransaction? t = null, params (string, object?)[] args)
    {
        var cmd = new NpgsqlCommand(sql, c, t);
        foreach (var (n, v) in args)
        {
            if (v is null or DBNull)
                cmd.Parameters.Add(n, NpgsqlDbType.Text).Value = DBNull.Value;
            else
                cmd.Parameters.AddWithValue(n, v);
        }
        return cmd;
    }
    public async Task Initialize(CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var cmd = Command(c, "SELECT version FROM schema_versions ORDER BY version DESC LIMIT 1");
        if (Convert.ToInt32(await cmd.ExecuteScalarAsync(ct)) != 3)
            throw new InvalidOperationException("Database migration required.");
        await using var seed = Command(c, "INSERT INTO configuration(id,version,payload) VALUES(1,1,@p::jsonb) ON CONFLICT(id) DO NOTHING", null, ("p", Json(new MonitorSettings())));
        await seed.ExecuteNonQueryAsync(ct);
    }
    public async Task<MonitorSettings> Settings(CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var q = Command(c, "SELECT payload::text FROM configuration WHERE id=1");
        var s = await q.ExecuteScalarAsync(ct);
        return s is string json ? Read<MonitorSettings>(json) : new();
    }
    public async Task<bool> SaveSettings(MonitorSettings settings, string actor, CancellationToken ct)
    {
        settings.Validate();
        await using var c = await source.OpenConnectionAsync(ct);
        await using var t = await c.BeginTransactionAsync(ct);
        await using (var l = Command(c, "SELECT pg_advisory_xact_lock(8192321)", t))
            await l.ExecuteNonQueryAsync(ct);
        await using (var r = Command(c, "SELECT version FROM configuration WHERE id=1 FOR UPDATE", t))
        {
            var v = await r.ExecuteScalarAsync(ct);
            if ((v == null ? 1 : Convert.ToInt32(v)) != settings.Version)
                return false;
        }
        await using (var l = Command(c, "SELECT pg_advisory_xact_lock(8192323)", t)) await l.ExecuteNonQueryAsync(ct);
        if (!settings.LicenseMonitoringEnabled)
        {
            await using var pause = Command(c, "UPDATE outbox SET status='Paused',updated_at=now() WHERE status='Pending' AND event_key LIKE 'license:%'", t);
            await pause.ExecuteNonQueryAsync(ct);
        }
        var next = settings with
        {
            Version = settings.Version + 1
        };
        await using (var q = Command(c, "INSERT INTO configuration VALUES(1,@version,@payload::jsonb) ON CONFLICT(id) DO UPDATE SET version=EXCLUDED.version,payload=EXCLUDED.payload", t, ("version", next.Version), ("payload", Json(next))))
            await q.ExecuteNonQueryAsync(ct);
        await AddAudit(c, t, actor, "settings.update", "configuration", $"Version {next.Version}; emergencyStop={next.EmergencyStop}", ct);
        await t.CommitAsync(ct);
        return true;
    }
    public async Task<DateTimeOffset?> Checkpoint(string stream, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var q = Command(c, "SELECT collected_through FROM checkpoints WHERE stream=@s", null, ("s", stream));
        var v = await q.ExecuteScalarAsync(ct);
        return v is DateTime d ? new DateTimeOffset(DateTime.SpecifyKind(d, DateTimeKind.Utc)) : null;
    }
    public async Task<int> SaveBatch(string stream, DateTimeOffset through, IReadOnlyList<SignInLog> logs, CancellationToken ct)
    {
        if (through.Offset != TimeSpan.Zero || logs.Any(l => l.TenantId == Guid.Empty || string.IsNullOrWhiteSpace(l.Id) || l.Id.Length > 1024 || l.OccurredAt.Offset != TimeSpan.Zero || l.OccurredAt > through))
            throw new ArgumentException("Invalid log batch.");
        await using var c = await source.OpenConnectionAsync(ct);
        await using var t = await c.BeginTransactionAsync(ct);
        int total = 0;
        foreach (var chunk in logs.Chunk(250))
        {
            await using var batch = new NpgsqlBatch(c, t);
            foreach (var l in chunk)
            {
                var b = new NpgsqlBatchCommand("INSERT INTO signins(tenant,id,occurred_at,user_id,category,payload) VALUES($1,$2,$3,$4,$5,$6) ON CONFLICT(tenant,id) DO NOTHING");
                b.Parameters.AddWithValue(l.TenantId);
                b.Parameters.AddWithValue(l.Id);
                b.Parameters.AddWithValue(l.OccurredAt);
                b.Parameters.Add(new()
                {
                    NpgsqlDbType = NpgsqlDbType.Text,
                    Value = (object?)l.UserId ?? DBNull.Value
                });
                b.Parameters.Add(new()
                {
                    NpgsqlDbType = NpgsqlDbType.Text,
                    Value = (object?)l.Category ?? DBNull.Value
                });
                b.Parameters.Add(new()
                {
                    NpgsqlDbType = NpgsqlDbType.Jsonb,
                    Value = Json(l)
                });
                batch.BatchCommands.Add(b);
            }
            total += await batch.ExecuteNonQueryAsync(ct);
        }
        await using (var q = Command(c, "INSERT INTO checkpoints VALUES(@s,@t) ON CONFLICT(stream) DO UPDATE SET collected_through=GREATEST(checkpoints.collected_through,EXCLUDED.collected_through)", t, ("s", stream), ("t", through)))
            await q.ExecuteNonQueryAsync(ct);
        await t.CommitAsync(ct);
        return total;
    }
    public async Task<IReadOnlyList<SignInLog>> History(DateTimeOffset from, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var q = Command(c, "SELECT payload::text FROM signins WHERE occurred_at>=@from ORDER BY occurred_at", null, ("from", from));
        var list = new List<SignInLog>();
        await using var r = await q.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            list.Add(Read<SignInLog>(r.GetString(0)));
        return list;
    }
    public async Task<Page<SignInLog>> Logs(int page, int size, string? user, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        const string filter = " WHERE (@u='' OR user_id=@u OR payload->>'userName' ILIKE @pattern)";
        await using var count = Command(c, "SELECT count(*) FROM signins" + filter, null, ("u", user ?? ""), ("pattern", "%" + (user ?? "") + "%"));
        long total = Convert.ToInt64(await count.ExecuteScalarAsync(ct));
        await using var q = Command(c, "SELECT payload::text FROM signins" + filter + " ORDER BY occurred_at DESC LIMIT @size OFFSET @offset", null, ("u", user ?? ""), ("pattern", "%" + (user ?? "") + "%"), ("size", size), ("offset", (page - 1) * size));
        var list = new List<SignInLog>();
        await using var r = await q.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            list.Add(Read<SignInLog>(r.GetString(0)));
        return new(list, total, page, size);
    }
    public async Task<Page<Incident>> Incidents(int page, int size, IncidentStatus? status, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        var st = status?.ToString() ?? "";
        await using var count = Command(c, "SELECT count(*) FROM incidents WHERE (@s='' OR status=@s)", null, ("s", st));
        long total = Convert.ToInt64(await count.ExecuteScalarAsync(ct));
        await using var q = Command(c, "SELECT payload::text FROM incidents WHERE (@s='' OR status=@s) ORDER BY updated_at DESC LIMIT @size OFFSET @offset", null, ("s", st), ("size", size), ("offset", (page - 1) * size));
        var list = new List<Incident>();
        await using var r = await q.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            list.Add(Read<Incident>(r.GetString(0)));
        return new(list, total, page, size);
    }
    public async Task<Incident?> Incident(Guid id, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var q = Command(c, "SELECT payload::text FROM incidents WHERE id=@id", null, ("id", id));
        var v = await q.ExecuteScalarAsync(ct);
        return v is string s ? Read<Incident>(s) : null;
    }
    public async Task<bool> UpsertIncident(Incident candidate, int cooldown, MonitorSettings settings, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var t = await c.BeginTransactionAsync(ct);
        await using (var l = Command(c, "SELECT pg_advisory_xact_lock(hashtextextended(@f,0))", t, ("f", candidate.Fingerprint)))
            await l.ExecuteNonQueryAsync(ct);
        Incident? old = null;
        await using (var q = Command(c, "SELECT payload::text FROM incidents WHERE fingerprint=@f ORDER BY updated_at DESC LIMIT 1 FOR UPDATE", t, ("f", candidate.Fingerprint)))
        {
            if (await q.ExecuteScalarAsync(ct) is string j)
                old = Read<Incident>(j);
        }
        if (old != null && candidate.LastSeen <= old.LastSeen)
            return false;
        bool merge = old != null && old.Status is IncidentStatus.Open or IncidentStatus.Investigating;
        var item = merge ? candidate with
        {
            Id = old!.Id,
            FirstSeen = old.FirstSeen,
            Status = old.Status,
            Note = old.Note,
            Assignee = old.Assignee,
            DueAt = old.DueAt,
            AssignedAt = old.AssignedAt
        } : candidate;
        bool notify = !merge || candidate.UpdatedAt - old!.UpdatedAt >= TimeSpan.FromMinutes(cooldown) || candidate.Severity > old.Severity;
        // UpdatedAt records last notification time so frequent matching logs cannot postpone notifications forever.
        if (merge && !notify)
            item = item with
            {
                UpdatedAt = old!.UpdatedAt
            };
        await using (var q = Command(c, "INSERT INTO incidents(id,fingerprint,updated_at,last_seen,status,payload) VALUES(@id,@f,@at,@last,@s,@p::jsonb) ON CONFLICT(id) DO UPDATE SET last_seen=EXCLUDED.last_seen,updated_at=EXCLUDED.updated_at,payload=EXCLUDED.payload", t, ("id", item.Id), ("f", item.Fingerprint), ("at", item.UpdatedAt), ("last", item.LastSeen), ("s", item.Status.ToString()), ("p", Json(item))))
            await q.ExecuteNonQueryAsync(ct);
        if (notify)
        foreach (var (recipient, backup, details) in NotificationPolicy.Match(item, settings.Routes))
        {
            var subject = $"Skyart Guard · {item.Severity} · {item.RuleName}";
            var body = details ? $"{item.Summary}\nOlay: {item.Id}\nZaman: {item.LastSeen:O}\nAyrıntılar için şirket içi panele giriş yapın." : $"{item.Severity} seviyesinde güvenlik olayı. Olay: {item.Id}. Ayrıntılar için yetkili şirket paneline giriş yapın.";
            await using var q = Command(c, "INSERT INTO outbox(id,incident_id,recipient,backup,subject,body) VALUES(@id,@i,@r,@b,@s,@body)", t, ("id", Guid.NewGuid()), ("i", item.Id), ("r", recipient), ("b", backup), ("s", subject), ("body", body));
            await q.ExecuteNonQueryAsync(ct);
        }
        await t.CommitAsync(ct);
        return notify;
    }
    public async Task UpdateIncident(Guid id, IncidentStatus status, string note, string actor, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var t = await c.BeginTransactionAsync(ct);
        await using var q = Command(c, "SELECT payload::text FROM incidents WHERE id=@id FOR UPDATE", t, ("id", id));
        var v = await q.ExecuteScalarAsync(ct);
        if (v is not string json)
            throw new KeyNotFoundException();
        var item = Read<Incident>(json) with
        {
            Status = status,
            Note = note
        };
        await using (var u = Command(c, "UPDATE incidents SET status=@s,payload=@p::jsonb WHERE id=@id", t, ("s", status.ToString()), ("p", Json(item)), ("id", id)))
            await u.ExecuteNonQueryAsync(ct);
        if (status is IncidentStatus.Resolved or IncidentStatus.FalsePositive)
        {
            await using var cancel = Command(c, "UPDATE outbox SET status='Cancelled' WHERE status='Pending' AND event_key LIKE @prefix", t, ("prefix", $"overdue:{id}:%"));
            await cancel.ExecuteNonQueryAsync(ct);
        }
        await AddAudit(c, t, actor, "incident.status", id.ToString(), $"{status}: {note}", ct);
        await t.CommitAsync(ct);
    }
    static async Task AddAudit(NpgsqlConnection c, NpgsqlTransaction? t, string actor, string operation, string target, string detail, CancellationToken ct)
    {
        await using var q = Command(c, "INSERT INTO audit VALUES(@id,@at,@actor,@op,@target,@detail)", t, ("id", Guid.NewGuid()), ("at", DateTimeOffset.UtcNow), ("actor", actor), ("op", operation), ("target", target), ("detail", detail));
        await q.ExecuteNonQueryAsync(ct);
    }
    public async Task Audit(string actor, string operation, string target, string detail, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await AddAudit(c, null, actor, operation, target, detail, ct);
    }
    public async Task<IReadOnlyList<AuditEntry>> AuditLog(CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var q = Command(c, "SELECT id,at,actor,operation,target,detail FROM audit ORDER BY at DESC LIMIT 200");
        var list = new List<AuditEntry>();
        await using var r = await q.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            list.Add(new(r.GetGuid(0), r.GetFieldValue<DateTimeOffset>(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5)));
        return list;
    }
    public async Task<ActionRequest?> ReserveAction(Incident incident, string user, ResponseAction action, string actor, int cap, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var t = await c.BeginTransactionAsync(ct);
        await using (var l = Command(c, "SELECT pg_advisory_xact_lock(8192322)", t))
            await l.ExecuteNonQueryAsync(ct);
        await using (var q = Command(c, "SELECT count(*) FROM actions WHERE at>now()-interval '1 hour'", t))
        if (Convert.ToInt64(await q.ExecuteScalarAsync(ct)) >= cap)
            return null;
        var item = new ActionRequest(Guid.NewGuid(), incident.Id, user, action, actor, DateTimeOffset.UtcNow, "Pending", "");
        await using (var q = Command(c, "INSERT INTO actions VALUES(@id,@i,@u,@a,@actor,@at,'Pending','') ON CONFLICT DO NOTHING", t, ("id", item.Id), ("i", item.IncidentId), ("u", user), ("a", action.ToString()), ("actor", actor), ("at", item.At)))
        if (await q.ExecuteNonQueryAsync(ct) == 0)
            return null;
        await AddAudit(c, t, actor, "response.request", item.Id.ToString(), $"{action}; target={user}; incident={incident.Id}", ct);
        await t.CommitAsync(ct);
        return item;
    }
    public async Task FinishAction(Guid id, string status, string reason, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var t = await c.BeginTransactionAsync(ct);
        await using (var q = Command(c, "UPDATE actions SET status=@s,reason=@r WHERE id=@id", t, ("s", status), ("r", reason), ("id", id)))
            await q.ExecuteNonQueryAsync(ct);
        await AddAudit(c, t, "system", "response.result", id.ToString(), $"{status}: {reason}", ct);
        await t.CommitAsync(ct);
    }
    public async Task<IReadOnlyList<ActionRequest>> Actions(CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var q = Command(c, "SELECT id,incident_id,user_id,action,requested_by,at,status,reason FROM actions ORDER BY at DESC LIMIT 200");
        var list = new List<ActionRequest>();
        await using var r = await q.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            list.Add(new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), Enum.Parse<ResponseAction>(r.GetString(3)), r.GetString(4), r.GetFieldValue<DateTimeOffset>(5), r.GetString(6), r.GetString(7)));
        return list;
    }
    public async Task<IReadOnlyList<Delivery>> Deliveries(CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var q = Command(c, "SELECT id,incident_id,recipient,backup,subject,body,attempts,next_attempt FROM outbox WHERE status='Pending' AND next_attempt<=now() ORDER BY created_at LIMIT 30");
        var list = new List<Delivery>();
        await using var r = await q.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            list.Add(new(r.GetGuid(0), r.GetGuid(1), r.GetString(2), r.GetBoolean(3), r.GetString(4), r.GetString(5), r.GetInt32(6), r.GetFieldValue<DateTimeOffset>(7)));
        return list;
    }
    public async Task FinishDelivery(Guid id, bool success, string? error, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var q = Command(c, "UPDATE outbox SET updated_at=now(),sent_at=CASE WHEN @ok THEN now() ELSE sent_at END,attempts=attempts+1,status=CASE WHEN @ok THEN 'Sent' WHEN attempts>=7 THEN 'Failed' ELSE 'Pending' END,error=@err,next_attempt=now()+least(3600,power(2,attempts+1)*30)*interval '1 second' WHERE id=@id", null, ("ok", success), ("err", (object?)error ?? DBNull.Value), ("id", id));
        await q.ExecuteNonQueryAsync(ct);
    }
    public async Task<object> DeliveryStats(CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var q = Command(c, "SELECT status,count(*) FROM outbox GROUP BY status");
        var result = new Dictionary<string, long>();
        await using var r = await q.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
            result[r.GetString(0)] = r.GetInt64(1);
        return result;
    }
    public async Task Cleanup(MonitorSettings settings, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var q = Command(c, "SELECT public.guard_cleanup(@raw,@inc)", null, ("raw", settings.RawRetentionDays), ("inc", settings.IncidentRetentionDays));
        await q.ExecuteNonQueryAsync(ct);
    }
}
