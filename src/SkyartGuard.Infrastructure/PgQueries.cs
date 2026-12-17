using Npgsql;
using SkyartGuard.Core;
namespace SkyartGuard.Infrastructure;
public sealed partial class PgStore
{
    public async Task<OperationalStatus> OperationalStatus(CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var q = Command(c, """
            SELECT count(*) FILTER(WHERE status='Pending'),min(created_at) FILTER(WHERE status='Pending'),
                count(*) FILTER(WHERE status IN ('Failed','Pending') AND error IS NOT NULL AND updated_at>=now()-interval '1 hour') FROM outbox
            WHERE status='Pending' OR (status='Failed' AND updated_at>=now()-interval '1 hour')
            """);
        q.CommandTimeout=10;
        await using var r=await q.ExecuteReaderAsync(ct); await r.ReadAsync(ct);
        return new(r.GetInt64(0),r.IsDBNull(1)?null:r.GetFieldValue<DateTimeOffset>(1),r.GetInt64(2));
    }

    public async Task<DependencyReport?> DependencyHealth(CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var q = Command(c,"SELECT payload::text FROM dependency_health WHERE id=1");
        return await q.ExecuteScalarAsync(ct) is string json ? Read<DependencyReport>(json) : null;
    }
    public async Task SaveDependencyHealth(DependencyReport report, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var q = Command(c,"INSERT INTO dependency_health VALUES(1,@p::jsonb) ON CONFLICT(id) DO UPDATE SET payload=EXCLUDED.payload",null,("p",Json(report)));
        await q.ExecuteNonQueryAsync(ct);
    }
    public async Task<IReadOnlyList<SignInLog>> DetectionHistory(Guid tenant, MonitorSettings settings, DateTimeOffset now, CancellationToken ct, int maximumRecords = int.MaxValue)
    {
        var rules = settings.Rules.Where(r => r.Enabled).ToArray();
        if (rules.Length == 0) return [];
        // Push tenant, time and event-category selection to PostgreSQL. Never load a month of raw baseline events.
        await using var c = await source.OpenConnectionAsync(ct);
        await using var q = Command(c, "", null, ("tenant", tenant), ("now", now));
        var predicates = new List<string>();
        for (int n = 0; n < rules.Length; n++)
        {
            var r = rules[n];
            string kind = r.Kind switch {
                RuleKind.FailedUser or RuleKind.PasswordSpray or RuleKind.TenantBurst => "category='signIn' AND payload->>'errorCode' IN ('50126','50034','50053')",
                RuleKind.SuccessAfterFailures => "category='signIn' AND payload->>'errorCode' IN ('0','50126','50034','50053')",
                RuleKind.DeviceCount or RuleKind.NewDevice => "category='signIn' AND payload->>'errorCode'='0' AND coalesce(payload->>'deviceId','')<>''",
                RuleKind.DirectoryChange => "category='directoryAudit'",
                RuleKind.MailForwarding => "category='mailForwarding'",
                _ => "FALSE"
            };
            q.Parameters.AddWithValue("from" + n, now.AddMinutes(-r.WindowMinutes));
            q.Parameters.AddWithValue("inc" + n, r.IncludedUserIds.Select(x=>x.ToLowerInvariant()).ToArray());
            q.Parameters.AddWithValue("exc" + n, r.ExcludedUserIds.Select(x=>x.ToLowerInvariant()).ToArray());
            predicates.Add($"(occurred_at>=@from{n} AND ({kind}) AND (cardinality(@inc{n})=0 OR lower(user_id)=ANY(@inc{n})) AND NOT(coalesce(lower(user_id),'')=ANY(@exc{n})))");
        }
        string recent = "SELECT payload FROM signins WHERE tenant=@tenant AND occurred_at<=@now AND (" + string.Join(" OR ", predicates) + ")";
        string sql = recent;
        var device = rules.Where(r => r.Kind == RuleKind.NewDevice).ToArray();
        if (device.Length > 0)
        {
            var start = now.AddMinutes(-device.Max(r => r.WindowMinutes));
            q.Parameters.AddWithValue("start", start);
            q.Parameters.AddWithValue("baseline", start.AddDays(-settings.DeviceBaselineDays));
            // One latest successful observation per historical device is sufficient for baseline membership.
            sql = $"""
                WITH recent AS ({recent}), active_users AS (
                    SELECT DISTINCT user_id FROM signins WHERE tenant=@tenant AND occurred_at BETWEEN @start AND @now
                    AND category='signIn' AND payload->>'errorCode'='0' AND coalesce(payload->>'deviceId','')<>''
                ), baseline AS (
                    SELECT DISTINCT ON (s.user_id,s.payload->>'deviceId') s.payload
                    FROM signins s JOIN active_users a ON a.user_id=s.user_id
                    WHERE s.tenant=@tenant AND s.occurred_at>=@baseline AND s.occurred_at<@start
                    AND s.category='signIn' AND s.payload->>'errorCode'='0' AND coalesce(s.payload->>'deviceId','')<>''
                    ORDER BY s.user_id,s.payload->>'deviceId',s.occurred_at DESC
                ) SELECT payload::text FROM recent UNION SELECT payload::text FROM baseline
                """;
        }
        else sql = "SELECT payload::text FROM (" + sql + ") AS selected";
        q.CommandText = sql + " LIMIT @record_limit";
        q.Parameters.AddWithValue("record_limit", (long)maximumRecords + 1);
        var records = new List<SignInLog>();
        await using var reader = await q.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            if (records.Count >= maximumRecords) throw new ArgumentException("Ön izleme veri sınırını aştı. Daha kısa kural pencereleri kullanın.");
            records.Add(Read<SignInLog>(reader.GetString(0)));
        }
        return records;
    }
    public async Task<Page<DeliveryHistory>> DeliveryHistory(int page, int size, string? status, string? recipient, bool? backup, CancellationToken ct)
    {
        if (status != null && !new[] { "Pending", "Sent", "Failed", "Cancelled", "Paused" }.Contains(status)) throw new ArgumentException("Geçersiz teslimat durumu.");
        if (recipient?.Length > 320) throw new ArgumentException("Alıcı araması çok uzun.");
        await using var c = await source.OpenConnectionAsync(ct);
        string filter = " WHERE (@s='' OR status=@s) AND (@r='' OR recipient ILIKE @pattern) AND (@b=-1 OR backup=(@b=1))";
        (string,object?)[] args = [("s", status ?? ""), ("r", recipient ?? ""), ("pattern", "%" + (recipient ?? "") + "%"), ("b", backup == null ? -1 : backup.Value ? 1 : 0)];
        await using var count = Command(c, "SELECT count(*) FROM outbox" + filter, null, args);
        long total = Convert.ToInt64(await count.ExecuteScalarAsync(ct));
        await using var q = Command(c, "SELECT id,incident_id,recipient,backup,subject,status,attempts,created_at,next_attempt,sent_at,error FROM outbox" + filter + " ORDER BY created_at DESC,id DESC LIMIT @size OFFSET @offset", null, args);
        q.Parameters.AddWithValue("size", size); q.Parameters.AddWithValue("offset", (page-1)*size);
        var list = new List<DeliveryHistory>();
        await using var r = await q.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct)) list.Add(new(r.GetGuid(0),r.GetGuid(1),r.GetString(2),r.GetBoolean(3),r.GetString(4),r.GetString(5),r.GetInt32(6),r.GetFieldValue<DateTimeOffset>(7),r.GetFieldValue<DateTimeOffset>(8),r.IsDBNull(9)?null:r.GetFieldValue<DateTimeOffset>(9),r.IsDBNull(10)?null:r.GetString(10)));
        return new(list,total,page,size);
    }
    public async Task<bool> DeliveryPending(Guid id, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var q = Command(c, "SELECT 1 FROM outbox WHERE id=@id AND status='Pending'", null, ("id",id));
        return await q.ExecuteScalarAsync(ct) != null;
    }
}
