using Npgsql;
using SkyartGuard.Core;
namespace SkyartGuard.Infrastructure;

public sealed partial class PgStore
{
    public async Task RecordPanelAccess(PanelAccess access, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var t = await c.BeginTransactionAsync(ct);
        await AddAudit(c, t, access.Actor, "panel." + access.Event, access.Path, Json(access), ct);
        if (access.Event == "login")
        {
            await using var q = Command(c, "SELECT payload::text FROM configuration WHERE id=1", t);
            var s = Read<MonitorSettings>((string)(await q.ExecuteScalarAsync(ct))!);
            foreach (var recipient in s.PanelLoginRecipients.Distinct(StringComparer.OrdinalIgnoreCase))
                await Enqueue(c, t, new($"panel-login:{access.Id}", recipient, false,
                    "Skyart Guard · Panel oturumu açıldı",
                    $"Kullanıcı kimliği: {access.Actor}\nZaman (UTC): {access.At:O}\nBağlantı IP adresi: {access.Ip}\nTarayıcı bildirimi: {access.UserAgent}\nEntra cihaz beyanı: {access.EntraDeviceId ?? "yok"}\nIP ve tarayıcı bilgisi fiziksel cihaz kimliğini kanıtlamaz. Bu ileti sağlayıcı tarafından teslim edildiğinde bildirim teslimatlarında görünür."), ct);
        }
        await t.CommitAsync(ct);
    }
    public async Task<Page<PanelAccess>> PanelAccessLog(int page, string? actor, CancellationToken ct)
    {
        if (actor?.Length > 128) throw new ArgumentException("Kullanıcı araması çok uzun.");
        await using var c = await source.OpenConnectionAsync(ct);
        const string filter = " FROM audit WHERE operation LIKE 'panel.%' AND (@actor='' OR actor=@actor)";
        await using var count = Command(c, "SELECT count(*)" + filter, null, ("actor", actor ?? ""));
        long total = Convert.ToInt64(await count.ExecuteScalarAsync(ct));
        await using var q = Command(c, "SELECT detail" + filter + " ORDER BY at DESC,id DESC LIMIT 25 OFFSET @offset", null, ("actor", actor ?? ""), ("offset", (page - 1) * 25));
        var items = new List<PanelAccess>();
        await using var r = await q.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct)) items.Add(Read<PanelAccess>(r.GetString(0)));
        return new(items, total, page, 25);
    }
}
