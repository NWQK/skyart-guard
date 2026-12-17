namespace SkyartGuard.Core;

public interface IStore
{
    Task<OperationalStatus> OperationalStatus(CancellationToken ct);
    Task RecordPanelAccess(PanelAccess access, CancellationToken ct);
    Task<Page<PanelAccess>> PanelAccessLog(int page, string? actor, CancellationToken ct);
    Task<DependencyReport?> DependencyHealth(CancellationToken ct);
    Task SaveDependencyHealth(DependencyReport report, CancellationToken ct);
    Task Initialize(CancellationToken ct);
    Task<MonitorSettings> Settings(CancellationToken ct);
    Task<bool> SaveSettings(MonitorSettings settings, string actor, CancellationToken ct);
    Task<DateTimeOffset?> Checkpoint(string stream, CancellationToken ct);
    Task<int> SaveBatch(string stream, DateTimeOffset through, IReadOnlyList<SignInLog> logs, CancellationToken ct);
    Task<IReadOnlyList<SignInLog>> History(DateTimeOffset from, CancellationToken ct);
    Task<IReadOnlyList<SignInLog>> DetectionHistory(Guid tenant, MonitorSettings settings, DateTimeOffset now, CancellationToken ct, int maximumRecords = int.MaxValue);
    Task<Page<DeliveryHistory>> DeliveryHistory(int page, int size, string? status, string? recipient, bool? backup, CancellationToken ct);
    Task<bool> DeliveryPending(Guid id, CancellationToken ct);
    Task<Page<SignInLog>> Logs(int page, int size, string? user, CancellationToken ct);
    Task<Page<Incident>> Incidents(int page, int size, IncidentStatus? status, CancellationToken ct);
    Task<Incident?> Incident(Guid id, CancellationToken ct);
    Task<bool> UpsertIncident(Incident incident, int cooldown, MonitorSettings settings, CancellationToken ct);
    Task UpdateIncident(Guid id, IncidentStatus status, string note, string actor, CancellationToken ct);
    Task Audit(string actor, string operation, string target, string detail, CancellationToken ct);
    Task<IReadOnlyList<AuditEntry>> AuditLog(CancellationToken ct);
    Task<ActionRequest?> ReserveAction(Incident incident, string user, ResponseAction action, string actor, int cap, CancellationToken ct);
    Task FinishAction(Guid id, string status, string reason, CancellationToken ct);
    Task<IReadOnlyList<ActionRequest>> Actions(CancellationToken ct);
    Task<IReadOnlyList<Delivery>> Deliveries(CancellationToken ct);
    Task FinishDelivery(Guid id, bool success, string? error, CancellationToken ct);
    Task<object> DeliveryStats(CancellationToken ct);
    Task AssignIncident(Guid id, Assignment assignment, string actor, CancellationToken ct);
    Task<IReadOnlyList<LicenseRenewal>> Renewals(CancellationToken ct);
    Task MarkRenewed(Guid scheduleId, string period, string actor, CancellationToken ct);
    Task Schedule(DateTimeOffset now, CancellationToken ct);
    Task Cleanup(MonitorSettings settings, CancellationToken ct);
}
public interface ILogSource
{
    Task<IReadOnlyList<SignInLog>> Fetch(string stream, DateTimeOffset from, DateTimeOffset to, CancellationToken ct);
}
public interface IResponder
{
    Task Execute(string userId, ResponseAction action, CancellationToken ct);
}
public interface INotificationSender
{
    Task Send(Delivery delivery, CancellationToken ct); bool BackupConfigured
    {
        get;
    }
}
