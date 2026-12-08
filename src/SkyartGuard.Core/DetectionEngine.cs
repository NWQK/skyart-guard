using System.Security.Cryptography;
using System.Text;
namespace SkyartGuard.Core;

public sealed class DetectionEngine
{
    public IReadOnlyList<Incident> Detect(IReadOnlyList<SignInLog> history, MonitorSettings settings, DateTimeOffset now)
    {
        var output = new List<Incident>();
        var successfulByUser = history.Where(x => x.Successful && x.UserId != null).GroupBy(x => x.UserId!).ToDictionary(g => g.Key, g => g.ToArray());
        foreach (var rule in settings.Rules.Where(r => r.Enabled))
        {
            var records = history.Where(x => x.OccurredAt <= now && x.OccurredAt >= now.AddMinutes(-rule.WindowMinutes) && (rule.IncludedUserIds.Length == 0 || rule.IncludedUserIds.Contains(x.UserId ?? "", StringComparer.OrdinalIgnoreCase)) && !rule.ExcludedUserIds.Contains(x.UserId ?? "", StringComparer.OrdinalIgnoreCase)).ToArray();
            void Add(string subject, IEnumerable<SignInLog> logs, string summary, bool confidence = false)
            {
                var evidence = logs.DistinctBy(x => x.Id).ToArray();
                if (evidence.Length == 0)
                    return;
                var ids = evidence.Where(x => x.UserId != null).Select(x => x.UserId!).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                output.Add(new()
                {
                    Fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{rule.Id}:{subject}"))),
                    RuleId = rule.Id,
                    Kind = rule.Kind,
                    RuleName = rule.Name,
                    Severity = rule.Severity,
                    Subject = subject,
                    UserIds = ids,
                    Count = evidence.Length,
                    Summary = summary,
                    EvidenceIds = evidence.Select(x => x.Id).Take(200).ToArray(),
                    FirstSeen = evidence.Min(x => x.OccurredAt),
                    LastSeen = evidence.Max(x => x.OccurredAt),
                    UpdatedAt = now,
                    HighConfidence = confidence
                });
            }
            switch (rule.Kind)
            {
                case RuleKind.FailedUser:
                    foreach (var g in records.Where(x => x.InvalidCredential && x.UserId != null).GroupBy(x => x.UserId!))
                    if (g.Count() >= rule.Threshold)
                        Add(g.Key, g, $"{g.First().UserName}: {g.Count()} başarısız kimlik doğrulama; {rule.WindowMinutes} dakika.");
                    break;
                case RuleKind.PasswordSpray:
                    foreach (var g in records.Where(x => x.InvalidCredential && x.Ip != null).GroupBy(x => x.Ip!))
                    if (g.Select(x => x.UserId ?? x.UserName ?? x.Id).Distinct().Count() >= rule.Threshold)
                        Add(g.Key, g, $"{g.Key} adresinden {g.Select(x => x.UserId ?? x.UserName ?? x.Id).Distinct().Count()} farklı hesaba deneme.");
                    break;
                case RuleKind.TenantBurst:
                    var failures = records.Where(x => x.InvalidCredential).ToArray();
                    if (failures.Length >= rule.Threshold)
                        Add("tenant", failures, $"Şirket genelinde {failures.Length} başarısız giriş denemesi.");
                    break;
                case RuleKind.SuccessAfterFailures:
                    foreach (var success in records.Where(x => x.Successful && x.UserId != null).GroupBy(x => x.UserId!).Select(g => g.MaxBy(x => x.OccurredAt)!))
                    {
                        var failed = records.Where(x => x.UserId == success.UserId && x.InvalidCredential && x.OccurredAt < success.OccurredAt).ToArray();
                        if (failed.Length >= rule.Threshold)
                            Add(success.UserId!, failed.Append(success), $"{success.UserName}: {failed.Length} başarısız denemeden sonra başarılı giriş. Tek başına hesap ihlali kanıtı değildir.", success.Risk == "high");
                    }
                    break;
                case RuleKind.DeviceCount:
                    foreach (var g in records.Where(x => x.Successful && !string.IsNullOrWhiteSpace(x.DeviceId) && x.UserId != null).GroupBy(x => x.UserId!))
                    {
                        var n = g.Select(x => x.DeviceId).Distinct().Count();
                        if (n >= rule.Threshold)
                            Add(g.Key, g, $"{g.First().UserName}: {rule.WindowMinutes} dakikada {n} farklı kayıtlı cihaz. Aktif oturum sayısı değildir.");
                    }
                    break;
                case RuleKind.NewDevice:
                    foreach (var g in records.Where(x => x.Successful && x.UserId != null && !string.IsNullOrWhiteSpace(x.DeviceId)).GroupBy(x => (x.UserId, x.DeviceId)))
                    {
                        var first = g.MinBy(x => x.OccurredAt)!;
                        var older = successfulByUser.GetValueOrDefault(first.UserId!, []).Where(x => x.OccurredAt < first.OccurredAt && x.OccurredAt >= first.OccurredAt.AddDays(-settings.DeviceBaselineDays)).ToArray();
                        if (older.Any(x => !string.IsNullOrWhiteSpace(x.DeviceId)) && !older.Any(x => x.DeviceId == first.DeviceId))
                            Add($"{first.UserId}:{first.DeviceId}", g, $"{first.UserName}: geçmiş {settings.DeviceBaselineDays} günlük kayıtlarında görülmeyen cihaz. Cihaz otomatik olarak güvenilir ilan edilmez.");
                    }
                    break;
                case RuleKind.DirectoryChange:
                    foreach (var g in records.Where(x => x.Category == "directoryAudit").GroupBy(x => x.UserId ?? x.Id))
                        Add(g.Key, g, $"Dizin değişikliği: {g.First().Detail}");
                    break;
                case RuleKind.MailForwarding:
                    foreach (var g in records.Where(x => x.Category == "mailForwarding").GroupBy(x => x.UserId ?? x.Id))
                        Add(g.Key, g, $"Mail yönlendirme kuralı: {g.First().UserName}. İnceleyin.");
                    break;
            }
        }
        return output;
    }
    public static string? ResponseBlock(Incident incident, DetectionRule rule, MonitorSettings settings, string userId, bool automatic)
    {
        if (settings.EmergencyStop)
            return "Acil durdurma açık.";
        if (!incident.UserIds.Contains(userId, StringComparer.OrdinalIgnoreCase))
            return "Hesap olay kapsamında değil.";
        if (settings.ProtectedUserIds.Contains(userId, StringComparer.OrdinalIgnoreCase))
            return "Korunan hesap.";
        if (incident.Status is IncidentStatus.Resolved or IncidentStatus.FalsePositive)
            return "Olay kapalı.";
        if (automatic && (rule.Mode != ResponseMode.Automatic || !incident.HighConfidence))
            return "Otomatik müdahale için yeterli doğrulanmış sinyal yok.";
        if (!automatic && rule.Mode == ResponseMode.Observe)
            return "Kural gözlem modunda.";
        return null;
    }
}
