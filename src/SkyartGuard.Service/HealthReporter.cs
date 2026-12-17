using System.Text.Json;
using SkyartGuard.Core;
using SkyartGuard.Infrastructure;
namespace SkyartGuard.Service;

// No tenant/user/mail content or credentials in this local, ACL-protected status file.
public sealed class HealthReporter(IStore store, HealthState health, GuardConnectionOptions options, IConfiguration configuration, ILogger<HealthReporter> logger) : BackgroundService
{
    public static WatchdogSnapshot Evaluate(DateTimeOffset now, MonitorSettings settings, HealthState health, OperationalStatus? queue)
    {
        bool Fresh(DateTimeOffset? at, TimeSpan limit) => at.HasValue && at <= now.AddMinutes(1) && now-at <= limit;
        var limit=TimeSpan.FromMinutes(settings.StaleAfterMinutes);
        return new(now,queue!=null,health.CollectorLeaseAcquired,Fresh(health.LastCollection,limit) && string.IsNullOrEmpty(health.LastError),
            Fresh(health.LastDetection,limit),Fresh(health.LastDeliveryCycle,TimeSpan.FromMinutes(2)),
            queue!=null && queue.RecentFailedMail==0 && (queue.OldestPendingMail==null || now-queue.OldestPendingMail<TimeSpan.FromMinutes(10)));
    }
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if(!configuration.GetValue<bool>("Watchdog:Enabled") || options.Demo || !OperatingSystem.IsWindows()) return;
        string directory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"SkyartGuard","health");
        string file=Path.Combine(directory,"snapshot.json");
        try {
            while(!ct.IsCancellationRequested) {
                var now=DateTimeOffset.UtcNow; OperationalStatus? queue=null; MonitorSettings settings=new();
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(15));
                try { settings=await store.Settings(timeout.Token); queue=await store.OperationalStatus(timeout.Token); }
                catch(OperationCanceledException)when(ct.IsCancellationRequested){throw;}
                catch(Exception ex)when(ex is not OutOfMemoryException){logger.LogWarning("Health database probe failed ({Type})",ex.GetType().Name);}
                string temp=Path.Combine(directory,"snapshot-"+Guid.NewGuid().ToString("N")+".tmp");
                try {
                    // Setup creates this directory with service Modify and administrator/SYSTEM access.
                    if(!Directory.Exists(directory)) throw new DirectoryNotFoundException("Health directory not configured by setup.");
                    await File.WriteAllTextAsync(temp,JsonSerializer.Serialize(Evaluate(now,settings,health,queue),JsonDefaults.Options),ct);
                    File.Move(temp,file,overwrite:true);
                }
                catch(OperationCanceledException)when(ct.IsCancellationRequested){throw;}
                catch(Exception ex)when(ex is not OutOfMemoryException){logger.LogWarning("Health status file unavailable ({Type})",ex.GetType().Name);}
                finally {try{if(File.Exists(temp))File.Delete(temp);}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){}}
                await Task.Delay(TimeSpan.FromSeconds(30),ct);
            }
        } catch(OperationCanceledException)when(ct.IsCancellationRequested){}
    }
}
