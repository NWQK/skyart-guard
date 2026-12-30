using System.Net.Mail;
namespace SkyartGuard.Core;

public sealed record LicenseSchedule
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "Microsoft 365";
    public bool Enabled { get; init; } = true;
    public int RenewalDay { get; init; } = 1;
    public string[] Recipients { get; init; } = [];
    public bool Backup { get; init; }
}
public sealed record DigestSchedule
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = "Yönetici özeti";
    public bool Enabled { get; init; } = true;
    public bool Weekly { get; init; }
    public DayOfWeek Weekday { get; init; } = DayOfWeek.Monday;
    public int Hour { get; init; } = 9;
    public string[] Recipients { get; init; } = [];
    public string[] UserIds { get; init; } = [];
    public RuleKind[] Kinds { get; init; } = [];
    public bool Backup { get; init; }
}
public sealed record Assignment(string? Assignee, DateTimeOffset? DueAt);
public sealed record LicenseRenewal(Guid ScheduleId, string Period, DateTimeOffset At, string Actor);
public sealed record ConnectionTest(string Name, string Status, string Detail, long Milliseconds);
public sealed record ScheduledMessage(string Key, string Recipient, bool Backup, string Subject, string Body);
public static class OperationPolicy
{
    public static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
    public static DateTime Local(DateTimeOffset utc) => TimeZoneInfo.ConvertTime(utc, Zone).DateTime;
    public static DateTimeOffset Utc(DateTime local) => new(TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zone));
    public static void Emails(string[] values)
    {
        if (values == null || values.Length is < 1 or > 20 || values.Any(e => !MailAddress.TryCreate(e, out var p) || p.Address != e))
            throw new ArgumentException("Geçerli 1–20 e-posta alıcısı belirtin.");
    }
    public static DateTime RenewalDate(int year, int month, int day) => new(year, month, Math.Min(day, DateTime.DaysInMonth(year, month)));
    // Only the most urgent reached threshold is emitted after an outage.
    public static IEnumerable<(string Period, DateTime Date, int Threshold)> LicenseDue(LicenseSchedule s, DateTimeOffset now)
    {
        if (!s.Enabled) yield break;
        var today = Local(now).Date;
        for (int offset = 0; offset <= 1; offset++)
        {
            var month = new DateTime(today.Year, today.Month, 1).AddMonths(offset);
            var date = RenewalDate(month.Year, month.Month, s.RenewalDay);
            int days = (date - today).Days;
            if (days is >= 0 and <= 7)
                yield return (date.ToString("yyyy-MM"), date, days <= 5 ? 5 : 7);
        }
    }
    public static (DateTimeOffset From, DateTimeOffset To, string Key) DigestWindow(DigestSchedule s, DateTimeOffset now)
    {
        var local = Local(now);
        var end = local.Date.AddHours(s.Hour);
        if (end > local) end = end.AddDays(-1);
        if (s.Weekly) end = end.AddDays(-((7 + (int)end.DayOfWeek - (int)s.Weekday) % 7));
        return (Utc(end.AddDays(s.Weekly ? -7 : -1)), Utc(end), end.ToString("yyyyMMddHH"));
    }
    public static bool InDigest(Incident i, DigestSchedule s, DateTimeOffset from, DateTimeOffset to) =>
        i.LastSeen >= from && i.LastSeen < to && (s.Kinds.Length == 0 || s.Kinds.Contains(i.Kind)) &&
        (s.UserIds.Length == 0 || (i.UserIds.Length > 0 && i.UserIds.All(u => s.UserIds.Contains(u, StringComparer.OrdinalIgnoreCase))));
}

public sealed record DeliveryHistory(Guid Id, Guid IncidentId, string Recipient, bool Backup, string Subject, string Status, int Attempts, DateTimeOffset CreatedAt, DateTimeOffset NextAttempt, DateTimeOffset? SentAt, string? Error);
