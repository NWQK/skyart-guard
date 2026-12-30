using System.Text.Json.Serialization;
namespace SkyartGuard.Core;

public static class JsonDefaults
{
    public static readonly System.Text.Json.JsonSerializerOptions Options = new(System.Text.Json.JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
}
public enum Severity
{
    Low, Medium, High, Critical
}
public enum RuleKind
{
    FailedUser, PasswordSpray, TenantBurst, SuccessAfterFailures, DeviceCount, NewDevice, DirectoryChange, MailForwarding, SecurityUpdate
}
public enum IncidentStatus
{
    Open, Investigating, Resolved, FalsePositive
}
public enum ResponseMode
{
    Observe, Approval, Automatic
}
public enum ResponseAction
{
    RevokeSessions, DisableAccount
}
public sealed record SignInLog
{
    public required string Id
    {
        get; init;
    }
    public required Guid TenantId
    {
        get; init;
    }
    public string? UserId
    {
        get; init;
    }
    public string? UserName
    {
        get; init;
    }
    public DateTimeOffset OccurredAt
    {
        get; init;
    }
    public int ErrorCode
    {
        get; init;
    }
    public string? Ip
    {
        get; init;
    }
    public string? DeviceId
    {
        get; init;
    }
    public string? DeviceName
    {
        get; init;
    }
    public string? Country
    {
        get; init;
    }
    public string? Application
    {
        get; init;
    }
    public string? Risk
    {
        get; init;
    }
    public bool Interactive { get; init; } = true;
    public string Category { get; init; } = "signIn";
    public string? Detail
    {
        get; init;
    }
    public bool Successful => ErrorCode == 0 && Category == "signIn";
    public bool InvalidCredential => Category == "signIn" && ErrorCode is 50126 or 50034 or 50053;
}
public sealed record DetectionRule
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public RuleKind Kind
    {
        get; init;
    }
    public bool Enabled { get; init; } = true;
    public int WindowMinutes { get; init; } = 10;
    public int Threshold { get; init; } = 10;
    public int CooldownMinutes { get; init; } = 30;
    public Severity Severity { get; init; } = Severity.High;
    public ResponseMode Mode { get; init; } = ResponseMode.Observe;
    public ResponseAction Action { get; init; } = ResponseAction.RevokeSessions;
    public string[] IncludedUserIds { get; init; } = [];
    public string[] ExcludedUserIds { get; init; } = [];
}
public sealed record NotificationRoute
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "";
    public bool Enabled { get; init; } = true;
    public string[] Recipients { get; init; } = [];
    public string[] UserIds { get; init; } = [];
    public RuleKind[] Kinds { get; init; } = [];
    public Severity MinimumSeverity { get; init; } = Severity.High;
    public bool Backup
    {
        get; init;
    }
    public bool IncludeDetails
    {
        get; init;
    }
}
public sealed record MonitorSettings
{
    public int Version { get; init; } = 1;
    public int PollSeconds { get; init; } = 60;
    public int OverlapMinutes { get; init; } = 10;
    public int MaxBatchMinutes { get; init; } = 30;
    public int InitialLookbackMinutes { get; init; } = 60;
    public int RawRetentionDays { get; init; } = 90;
    public int IncidentRetentionDays { get; init; } = 365;
    public int DeviceBaselineDays { get; init; } = 30;
    public int StaleAfterMinutes { get; init; } = 15;
    public bool EmergencyStop { get; init; } = true;
    public int MaxActionsPerHour { get; init; } = 3;
    public string[] ProtectedUserIds { get; init; } = [];
    public DetectionRule[] Rules { get; init; } = DefaultRules();
    public NotificationRoute[] Routes { get; init; } = [];
    public bool UpdateChecksEnabled { get; init; } = true;
    public string[] PanelLoginRecipients { get; init; } = [];
    public int UpdateCheckHours { get; init; } = 24;
    public bool LicenseMonitoringEnabled { get; init; }
    public LicenseSchedule[] Licenses { get; init; } = [];
    public DigestSchedule[] Digests { get; init; } = [];
    public string[] EscalationRecipients { get; init; } = [];
    public bool EscalationBackup { get; init; }
    public static DetectionRule[] DefaultRules() => [
     new(){Name="Hesaba yoğun başarısız giriş",Kind=RuleKind.FailedUser},
  new(){Name="Aynı IP'den farklı hesaplar",Kind=RuleKind.PasswordSpray,Threshold=5},
  new(){Name="Şirket genelinde saldırı",Kind=RuleKind.TenantBurst,Threshold=100,Severity=Severity.Critical},
  new(){Name="Denemeler sonrası başarılı giriş",Kind=RuleKind.SuccessAfterFailures,Threshold=5,Severity=Severity.Critical},
  new(){Name="Fazla cihazdan giriş",Kind=RuleKind.DeviceCount,WindowMinutes=1440,Threshold=3,Severity=Severity.Medium},
  new(){Name="Alışılmadık cihaz",Kind=RuleKind.NewDevice,WindowMinutes=60,Threshold=1,Severity=Severity.Medium},
  new(){Name="MFA, rol veya uygulama izni değişikliği",Kind=RuleKind.DirectoryChange,WindowMinutes=60,Threshold=1},
  new(){Name="Mail yönlendirme kuralı",Kind=RuleKind.MailForwarding,WindowMinutes=60,Threshold=1}
    ];
    public void Validate()
    {
        static void Items<T>(T[]? values, int maximum)
        {
            if (values == null || values.Length > maximum || values.Any(x => x is null))
                throw new ArgumentException("Ayar listesi boş (null), çok uzun veya geçersiz öğe içeriyor.");
        }
        static void Ids(string[]? values)
        {
            Items(values, 500);
            if (values!.Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 512))
                throw new ArgumentException("Hesap kapsamı geçersiz.");
        }
        Items(Rules, 100); Items(Routes, 100); Items(Licenses, 100); Items(Digests, 100);
        Items(PanelLoginRecipients, 20); Items(EscalationRecipients, 20); Ids(ProtectedUserIds);
        foreach (var r in Rules) { Ids(r.IncludedUserIds); Ids(r.ExcludedUserIds); }
        foreach (var r in Routes) { Ids(r.UserIds); Items(r.Kinds, Enum.GetValues<RuleKind>().Length); Items(r.Recipients, 20); }
        foreach (var d in Digests) { Ids(d.UserIds); Items(d.Kinds, Enum.GetValues<RuleKind>().Length); Items(d.Recipients, 20); }
        foreach (var l in Licenses) Items(l.Recipients, 20);
        if (Version is < 1 or int.MaxValue) throw new ArgumentException("Ayar sürümü geçersiz.");
        if (PanelLoginRecipients.Length > 0) OperationPolicy.Emails(PanelLoginRecipients);
        if (UpdateCheckHours is < 1 or > 168) throw new ArgumentException("Bağımlılık kontrol aralığı 1–168 saat olmalı.");
        if (PollSeconds is < 10 or > 3600 || OverlapMinutes is < 1 or > 1440 || MaxBatchMinutes <= OverlapMinutes || MaxBatchMinutes > 1440 || InitialLookbackMinutes is < 1 or > 10080)
            throw new ArgumentException("Toplama süreleri geçersiz.");
        if (RawRetentionDays is < 7 or > 730 || IncidentRetentionDays < RawRetentionDays || IncidentRetentionDays > 3650 || DeviceBaselineDays is < 1 or > 90 || StaleAfterMinutes is < 2 or > 1440 || MaxActionsPerHour is < 1 or > 20)
            throw new ArgumentException("Saklama veya güvenlik sınırları geçersiz.");
        if (Rules.Length > 100 || Routes.Length > 100 || Rules.Select(x => x.Id).Distinct().Count() != Rules.Length || Routes.Select(x => x.Id).Distinct().Count() != Routes.Length)
            throw new ArgumentException("Kural sayısı veya kimlikleri geçersiz.");
        if (Licenses.Length > 100 || Digests.Length > 100 || Licenses.Select(x => x.Id).Distinct().Count() != Licenses.Length || Digests.Select(x => x.Id).Distinct().Count() != Digests.Length)
            throw new ArgumentException("Zamanlama sayısı veya kimlikleri geçersiz.");
        if (EscalationRecipients.Length > 0) OperationPolicy.Emails(EscalationRecipients);
        foreach (var l in Licenses)
        {
            if (l.Id == Guid.Empty || (string.IsNullOrWhiteSpace(l.Name) || l.Name.Length > 160) || l.RenewalDay is < 1 or > 31) throw new ArgumentException("Lisans ayarları geçersiz.");
            OperationPolicy.Emails(l.Recipients);
        }
        foreach (var d in Digests)
        {
            if (d.Id == Guid.Empty || (string.IsNullOrWhiteSpace(d.Name) || d.Name.Length > 160) || d.Hour is < 0 or > 23 || !Enum.IsDefined(d.Weekday) || d.UserIds.Length > 500 || d.Kinds.Any(k => !Enum.IsDefined(k))) throw new ArgumentException("Özet ayarları geçersiz.");
            OperationPolicy.Emails(d.Recipients);
        }
        foreach (var r in Rules)
        if (r.Id == Guid.Empty || r.Kind == RuleKind.SecurityUpdate || !Enum.IsDefined(r.Kind) || !Enum.IsDefined(r.Severity) || !Enum.IsDefined(r.Mode) || !Enum.IsDefined(r.Action) || r.WindowMinutes is < 1 or > 10080 || r.WindowMinutes > RawRetentionDays * 1440 || r.Threshold is < 1 or > 100000 || r.CooldownMinutes is < 1 or > 1440 || (string.IsNullOrWhiteSpace(r.Name) || r.Name.Length > 160) || r.ExcludedUserIds.Length > 500 || r.IncludedUserIds.Length > 500)
            throw new ArgumentException("Kural ayarları geçersiz.");
        foreach (var r in Routes)
        {
            if (r.Id == Guid.Empty || r.Recipients.Length is < 1 or > 20 || r.UserIds.Length > 500 || (string.IsNullOrWhiteSpace(r.Name) || r.Name.Length > 160) || !Enum.IsDefined(r.MinimumSeverity) || r.Kinds.Any(k => !Enum.IsDefined(k)))
                throw new ArgumentException("Bildirim kuralı geçersiz.");
            foreach (var email in r.Recipients)
            if (!System.Net.Mail.MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
                throw new ArgumentException("Alıcı e-posta adresi geçersiz.");
        }
    }
}
public sealed record Incident
{
    public string? Assignee { get; init; }
    public DateTimeOffset? DueAt { get; init; }
    public DateTimeOffset? AssignedAt { get; init; }
    public Guid Id { get; init; } = Guid.NewGuid();
    public required string Fingerprint
    {
        get; init;
    }
    public Guid RuleId
    {
        get; init;
    }
    public RuleKind Kind
    {
        get; init;
    }
    public string RuleName { get; init; } = "";
    public Severity Severity
    {
        get; init;
    }
    public IncidentStatus Status
    {
        get; init;
    }
    public string Subject { get; init; } = "";
    public string[] UserIds { get; init; } = [];
    public int Count
    {
        get; init;
    }
    public string Summary { get; init; } = "";
    public string[] EvidenceIds { get; init; } = [];
    public DateTimeOffset FirstSeen
    {
        get; init;
    }
    public DateTimeOffset LastSeen
    {
        get; init;
    }
    public DateTimeOffset UpdatedAt
    {
        get; init;
    }
    public bool HighConfidence
    {
        get; init;
    }
    public string? Note
    {
        get; init;
    }
}
public sealed record AuditEntry(Guid Id, DateTimeOffset At, string Actor, string Operation, string Target, string Detail);
public sealed record ActionRequest(Guid Id, Guid IncidentId, string UserId, ResponseAction Action, string RequestedBy, DateTimeOffset At, string Status, string Reason);
public sealed record Delivery(Guid Id, Guid IncidentId, string Recipient, bool Backup, string Subject, string Body, int Attempts, DateTimeOffset NextAttempt);
public sealed record ServiceHealth(DateTimeOffset? LastCollection, DateTimeOffset? LastDetection, string? LastError, string Source, bool BackupConfigured);
public sealed record Page<T>(IReadOnlyList<T> Items, long Total, int Number, int Size);
public static class NotificationPolicy
{
    public static IEnumerable<(string Recipient, bool Backup, bool Details)> Match(Incident i, IEnumerable<NotificationRoute> routes) => routes.Where(r => r.Enabled && i.Severity >= r.MinimumSeverity && (r.Kinds.Length == 0 || r.Kinds.Contains(i.Kind)) && (r.UserIds.Length == 0 || (i.UserIds.Length > 0 && i.UserIds.All(u => r.UserIds.Contains(u, StringComparer.OrdinalIgnoreCase))))).SelectMany(r => r.Recipients.Select(e => (Recipient: e.ToLowerInvariant(), r.Backup, Details: r.IncludeDetails && !r.Backup))).GroupBy(x => (x.Recipient, x.Backup)).Select(g => (g.Key.Recipient, g.Key.Backup, g.All(x => x.Details)));
}
