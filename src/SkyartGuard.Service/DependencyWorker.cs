using SkyartGuard.Core;
using SkyartGuard.Infrastructure;
namespace SkyartGuard.Service;
public sealed class DependencyWorker(IStore store, IDependencyChecker checker, HealthState health, GuardConnectionOptions connection, ILogger<DependencyWorker> logger) : BackgroundService
{
    readonly SemaphoreSlim wake = new(0, 1); readonly object sync = new();
    DateTimeOffset lastRequested, retryAfter;
    public void Wake()
    {
        lock(sync)
        {
            if (DateTimeOffset.UtcNow-lastRequested < TimeSpan.FromMinutes(1)) throw new ArgumentException("Yeni kontrol için en az bir dakika bekleyin.");
            lastRequested=DateTimeOffset.UtcNow;
            if(wake.CurrentCount==0)wake.Release();
        }
    }
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        bool forced=false;
        try
        {
            while(!ct.IsCancellationRequested)
            {
                if(!connection.Demo && health.CollectorLeaseAcquired)
                try
                {
                    var settings=await store.Settings(ct);var previous=await store.DependencyHealth(ct);
                    if(settings.UpdateChecksEnabled && DateTimeOffset.UtcNow>=retryAfter && (forced || previous==null || DateTimeOffset.UtcNow-previous.CheckedAt>=TimeSpan.FromHours(settings.UpdateCheckHours)))
                    {
                        var report=await checker.Check(ct);await store.SaveDependencyHealth(report,ct);
                        await store.Audit("system","dependency.check","installed-catalog",$"Packages={report.Packages.Count}; findings={report.Findings.Count}; complete={report.VulnerabilityScanComplete}",ct);
                        if(report.VulnerabilityScanComplete)
                        foreach(var f in report.Findings)
                        {
                            var i=new Incident{Fingerprint=$"dependency:{f.Ecosystem}:{f.Package}:{f.AdvisoryId}",Kind=RuleKind.SecurityUpdate,RuleName="Bağımlılık güvenlik uyarısı",Subject=f.Package,Severity=Severity.High,Summary=$"{f.Package} {f.Version}: {f.AdvisoryId}. Duyuru: {f.Url}. Önem derecesi/kullanım koşulları ayrıca doğrulanmalı; bu bildirim ihtiyatlı olarak High yönlendirilir.",Count=1,FirstSeen=report.CheckedAt,LastSeen=report.CheckedAt,UpdatedAt=report.CheckedAt,EvidenceIds=[f.AdvisoryId]};
                            await store.UpsertIncident(i,1440,settings,ct);
                        }
                    }
                }
                catch(OperationCanceledException)when(ct.IsCancellationRequested){throw;}
                catch(Exception ex)when(ex is not OutOfMemoryException){retryAfter=DateTimeOffset.UtcNow.AddMinutes(5);logger.LogWarning("Dependency check failed ({Type}); will retry",ex.GetType().Name);}
                forced=await wake.WaitAsync(TimeSpan.FromMinutes(1),ct);
            }
        }
        catch(OperationCanceledException)when(ct.IsCancellationRequested){}
    }
}
