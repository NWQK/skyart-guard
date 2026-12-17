namespace SkyartGuard.Core;
public sealed record OperationalStatus(long PendingMail, DateTimeOffset? OldestPendingMail, long RecentFailedMail);
public sealed record WatchdogSnapshot(DateTimeOffset GeneratedAt, bool DatabaseAvailable, bool CollectorLease,
    bool CollectionHealthy, bool DetectionHealthy, bool DeliveryLoopHealthy, bool DeliveryHealthy);
