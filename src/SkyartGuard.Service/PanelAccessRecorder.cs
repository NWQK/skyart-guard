using System.Security.Claims;
using System.Collections.Concurrent;
using SkyartGuard.Core;
namespace SkyartGuard.Service;

public sealed class PanelAccessRecorder(IStore store, ILogger<PanelAccessRecorder> logger)
{
    readonly ConcurrentDictionary<string, DateTimeOffset> denied = new();
    public async Task Record(HttpContext c, ClaimsPrincipal? principal, string eventName, int status, CancellationToken ct)
    {
        string Limit(string? value, int n) => new((value ?? "").Where(x => !char.IsControl(x)).Take(n).ToArray());
        string ip = c.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown";
        if (eventName == "denied")
        {
            // Bound anonymous audit amplification without trusting X-Forwarded-For.
            var now = DateTimeOffset.UtcNow;
            if (denied.TryGetValue(ip, out var until) && until > now) return;
            if (denied.Count > 4096) foreach (var item in denied.Where(x => x.Value < now)) denied.TryRemove(item.Key, out _);
            if (denied.Count > 4096) { logger.LogWarning("Panel access audit throttle capacity reached."); return; }
            denied[ip] = now.AddMinutes(1);
        }
        var p = principal ?? c.User;
        await store.RecordPanelAccess(new(Guid.NewGuid(), DateTimeOffset.UtcNow,
            Limit(p.FindFirstValue("oid") ?? "anonymous", 128), eventName, ip,
            Limit(c.Request.Headers.UserAgent, 512), Limit(p.FindFirstValue("skyart_session"), 64),
            p.FindFirstValue("deviceid") is string device ? Limit(device, 128) : null,
            Limit(c.Request.Method, 10), Limit(c.Request.Path, 160), status), ct);
    }
    public async Task BestEffort(HttpContext c, string name, int status)
    {
        try { using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)); await Record(c, null, name, status, timeout.Token); }
        catch (Exception ex) { logger.LogError("Panel audit could not be stored ({Type}); trace {Trace}", ex.GetType().Name, c.TraceIdentifier); }
    }
}
