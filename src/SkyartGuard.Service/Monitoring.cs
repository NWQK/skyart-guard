using Npgsql;
using SkyartGuard.Core;
using SkyartGuard.Infrastructure;
namespace SkyartGuard.Service;

public sealed class HealthState
{
    public DateTimeOffset? LastDeliveryCycle { get; set; }
    public bool CollectorLeaseAcquired
    {
        get; set;
    }
    public DateTimeOffset? LastCollection
    {
        get; set;
    }
    public DateTimeOffset? LastDetection
    {
        get; set;
    }
    public string? LastError
    {
        get; set;
    }
    public Dictionary<string, DateTimeOffset> Streams { get; } = [];
    public ServiceHealth Snapshot(GuardConnectionOptions c, INotificationSender n) => new(LastCollection, LastDetection, LastError, c.Demo ? "Demo" : "Microsoft Graph", n.BackupConfigured);
}
public sealed class ResponseService(IStore store, IResponder responder, GuardConnectionOptions connection)
{
    public async Task<ActionRequest> Execute(Guid incidentId, string user, string actor, bool automatic, CancellationToken ct)
    {
        if (string.Equals(user, actor, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Kendi hesabınıza müdahale edemezsiniz.");
        if (connection.Demo)
            throw new ArgumentException("Demo modunda gerçek müdahale kapalı.");
        var settings = await store.Settings(ct);
        var i = await store.Incident(incidentId, ct) ?? throw new KeyNotFoundException();
        var rule = settings.Rules.SingleOrDefault(x => x.Id == i.RuleId && x.Enabled) ?? throw new ArgumentException("Kural kapalı veya silinmiş.");
        var block = DetectionEngine.ResponseBlock(i, rule, settings, user, automatic);
        if (block != null)
            throw new ArgumentException(block);
        var req = await store.ReserveAction(i, user, rule.Action, actor, settings.MaxActionsPerHour, ct) ?? throw new ArgumentException("Saatlik müdahale sınırı veya tekrar işlem engeli.");
        try
        {
            await responder.Execute(user, rule.Action, ct);
            await store.FinishAction(req.Id, "Succeeded", "Graph işlemi kabul etti. Oturum etkisi uygulamaya göre gecikebilir.", ct);
            return req with
            {
                Status = "Succeeded"
            };
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        { // A remote timeout can mean the action succeeded; never retry blindly.
            await store.FinishAction(req.Id, "Unknown", $"Sonuç doğrulanamadı ({ex.GetType().Name}); manuel kontrol gerekli.", CancellationToken.None);
            throw new ArgumentException("İşlem sonucu doğrulanamadı. Tekrar denemeden önce Entra'yı kontrol edin.");
        }
    }
}
public sealed class MonitoringWorker(IStore store, ILogSource source, NpgsqlDataSource db, DetectionEngine engine, ResponseService responses, GuardConnectionOptions connection, HealthState health, ILogger<MonitoringWorker> logger) : BackgroundService
{
    readonly DateTimeOffset started = DateTimeOffset.UtcNow;
    DateTimeOffset lastCleanup = DateTimeOffset.MinValue;
    readonly Dictionary<string, DateTimeOffset> retryAfter = [];
    readonly Dictionary<string, string> observedErrors = [];
    readonly SemaphoreSlim wake = new(0, 1);
    public void Wake()
    {
        try
        {
            wake.Release();
        }
        catch (SemaphoreFullException) { }
    }
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // This deployment supports one collector; prevent two service installations sharing a DB from duplicating delivery/action jobs.
        await using var lease = await db.OpenConnectionAsync(stoppingToken);
        await using var take = new NpgsqlCommand("SELECT pg_try_advisory_lock(8192320)", lease);
        if (await take.ExecuteScalarAsync(stoppingToken) is not true)
            throw new InvalidOperationException("Another Skyart Guard collector owns this database.");
        health.CollectorLeaseAcquired = true;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                // Verify the lock-owning session is still alive before doing more work.
                await using (var ping = new NpgsqlCommand("SELECT 1", lease))
                    await ping.ExecuteScalarAsync(stoppingToken);
                var settings = await store.Settings(stoppingToken);
                var streams = new List<string> { "signins" };
                if (connection.DirectoryAuditEnabled)
                    streams.Add("directory");
                if (connection.InboxRulesEnabled)
                    streams.Add("mail");
                foreach (var stream in streams)
                {
                    if (retryAfter.TryGetValue(stream, out var until) && until > DateTimeOffset.UtcNow)
                        continue;
                    try
                    {
                        var checkpoint = await store.Checkpoint(stream, stoppingToken);
                        var now = DateTimeOffset.UtcNow;
                        if (checkpoint > now)
                            throw new InvalidOperationException("Checkpoint is in the future.");
                        var from = (checkpoint ?? now.AddMinutes(-settings.InitialLookbackMinutes)).AddMinutes(-settings.OverlapMinutes);
                        var to = from.AddMinutes(settings.MaxBatchMinutes);
                        if (to > now)
                            to = now;
                        var logs = await source.Fetch(stream, from, to, stoppingToken);
                        if (logs.Any(x => x.TenantId != connection.TenantId || x.OccurredAt < from || x.OccurredAt > to))
                            throw new InvalidDataException("Source returned records outside tenant/window.");
                        int count = await store.SaveBatch(stream, to, logs, stoppingToken);
                        health.LastCollection = now;
                        health.Streams[stream] = now;
                        health.LastError = null;
                        observedErrors.Remove(stream);
                        logger.LogInformation("Stream {Stream}: {Received} received, {Inserted} inserted; through {Through}", stream, logs.Count, count, to);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
                    catch (Exception ex) when (ex is GraphFailure or HttpRequestException or TimeoutException or NpgsqlException or Azure.Identity.AuthenticationFailedException or TaskCanceledException)
                    {
                        string safe = $"{stream}: {ex.GetType().Name}" + (ex is GraphFailure g ? $" HTTP {g.Status}" : "");
                        health.LastError = safe;
                        logger.LogWarning("Collection failed: {SafeError}", safe);
                        int delay = ex is GraphFailure f ? Math.Clamp(f.RetryAfter, settings.PollSeconds, 3600) : settings.PollSeconds;
                        retryAfter[stream] = DateTimeOffset.UtcNow.AddSeconds(delay);
                        if (!observedErrors.TryGetValue(stream, out var old) || old != safe)
                        {
                            await store.Audit("system", "collection.error", stream, safe, stoppingToken);
                            observedErrors[stream] = safe;
                        }
                    }
                }
                health.LastCollection = streams.All(s => health.Streams.ContainsKey(s)) ? streams.Min(s => health.Streams[s]) : null;
                health.LastError = observedErrors.Count == 0 ? null : string.Join("; ", observedErrors.Values);
                await Detect(settings, stoppingToken);
                foreach (var stream in streams)
                {
                    var last = health.Streams.GetValueOrDefault(stream, started);
                    if (DateTimeOffset.UtcNow - last > TimeSpan.FromMinutes(settings.StaleAfterMinutes))
                        await HealthAlert(stream, settings, stoppingToken);
                }
                if (DateTimeOffset.UtcNow - lastCleanup > TimeSpan.FromHours(1))
                {
                    await store.Cleanup(settings, stoppingToken);
                    lastCleanup = DateTimeOffset.UtcNow;
                }
                await wake.WaitAsync(TimeSpan.FromSeconds(settings.PollSeconds), stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { logger.LogInformation("Collector stopped."); }
        finally { health.CollectorLeaseAcquired = false; }
    }
    async Task Detect(MonitorSettings settings, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var history = await store.DetectionHistory(connection.TenantId, settings, now, ct);
        foreach (var i in engine.Detect(history.Where(l => l.TenantId == connection.TenantId).ToArray(), settings, now))
        {
            var rule = settings.Rules.Single(r => r.Id == i.RuleId);
            bool changed = await store.UpsertIncident(i, rule.CooldownMinutes, settings, ct);
            if (changed && rule.Mode == ResponseMode.Automatic && i.HighConfidence)
            {
                var saved = (await store.Incidents(1, 100, IncidentStatus.Open, ct)).Items.FirstOrDefault(x => x.Fingerprint == i.Fingerprint);
                if (saved != null)
                foreach (var user in saved.UserIds)
                    try
                    {
                        await responses.Execute(saved.Id, user, "automation", true, ct);
                    }
                    catch (ArgumentException) { }
            }
        }
        health.LastDetection = now;
    }
    async Task HealthAlert(string stream, MonitorSettings settings, CancellationToken ct)
    {
        // Stable per-hour evidence ID prevents notification storms while an outage continues.
        var at = DateTimeOffset.UtcNow;
        var i = new Incident { Fingerprint = "health:" + stream, RuleName = "Log akışı kesintisi", Kind = RuleKind.TenantBurst, Severity = Severity.Critical, Subject = stream, Summary = $"{stream} akışında {settings.StaleAfterMinutes} dakikadır başarılı toplama yok.", FirstSeen = at, LastSeen = new DateTimeOffset(at.Year, at.Month, at.Day, at.Hour, 0, 0, TimeSpan.Zero), UpdatedAt = at };
        await store.UpsertIncident(i, 60, settings, ct);
    }
}
public sealed class DeliveryWorker(IStore store, INotificationSender sender, GuardConnectionOptions options, HealthState health, ILogger<DeliveryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                try { await RunCycle(ct); health.LastDeliveryCycle=DateTimeOffset.UtcNow; }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (Exception ex) when (ex is NpgsqlException or TimeoutException or HttpRequestException or TaskCanceledException)
                {
                    logger.LogWarning("Delivery queue unavailable ({Type}); next cycle will retry. Provider acceptance followed by a DB failure can cause a duplicate delivery.", ex.GetType().Name);
                }
                await Task.Delay(TimeSpan.FromSeconds(15), ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
    }
    public async Task RunCycle(CancellationToken ct)
    {
        if (health.CollectorLeaseAcquired)
        {
            try { await store.Schedule(DateTimeOffset.UtcNow, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) when (ex is not OutOfMemoryException) { logger.LogWarning("Scheduled operations failed ({Type}); will retry", ex.GetType().Name); }
        }
        if (!options.Demo && health.CollectorLeaseAcquired)
        foreach (var d in await store.Deliveries(ct))
        {
            try
            {
                if (!await store.DeliveryPending(d.Id, ct)) continue;
                await sender.Send(d, ct);
                await store.FinishDelivery(d.Id, true, null, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) when (ex is not OutOfMemoryException) { await store.FinishDelivery(d.Id, false, ex.GetType().Name, ct); logger.LogWarning("Notification failed ({Type}); queued for retry", ex.GetType().Name); }
        }
    }

}
