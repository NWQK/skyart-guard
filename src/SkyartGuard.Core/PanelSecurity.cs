namespace SkyartGuard.Core;

public sealed record PanelAccess(Guid Id, DateTimeOffset At, string Actor, string Event,
    string Ip, string UserAgent, string Session, string? EntraDeviceId, string Method, string Path, int Status);
public sealed record PreviewInput(DateTimeOffset At, MonitorSettings? Settings);
public sealed record PreviewAccount(string UserId, string Action, string? ManualBlock, string? AutomaticBlock);
public sealed record PreviewEvent(string RuleName, RuleKind Kind, string Summary, int Count, PreviewAccount[] Accounts);
public sealed record PreviewReport(DateTimeOffset At, int EvidenceCount, PreviewEvent[] Events, string Notice);

public static class PanelPolicy
{
    public static readonly string[] Roles = ["Skyart.Admin", "Skyart.Analyst", "Skyart.Viewer", "Skyart.ScopedViewer"];
    public static PreviewReport Preview(IReadOnlyList<SignInLog> logs, MonitorSettings settings,
        DateTimeOffset at, string actor, bool demo, bool responseConfigured)
    {
        settings.Validate();
        var events = new DetectionEngine().Detect(logs, settings, at).Select(i =>
        {
            var rule = settings.Rules.Single(r => r.Id == i.RuleId);
            string? Block(string user, bool automatic) => demo ? "Demo ortamı." :
                !responseConfigured ? "Müdahale kimliği yapılandırılmamış." :
                string.Equals(user, actor, StringComparison.OrdinalIgnoreCase) ? "Kendi hesabınıza müdahale edilemez." :
                DetectionEngine.ResponseBlock(i, rule, settings, user, automatic);
            return new PreviewEvent(i.RuleName, i.Kind, i.Summary, i.Count,
                i.UserIds.Select(u => new PreviewAccount(u, rule.Action.ToString(), Block(u, false), Block(u, true))).ToArray());
        }).ToArray();
        return new(at, logs.Count, events, "Salt ön izleme: hesap, olay, e-posta veya müdahale kuyruğu değiştirilmez. Saatlik sınır ve önceki müdahale rezervasyonları gerçek işlem sırasında ayrıca kontrol edilir. Sonuç yalnızca eldeki kayıtlara dayanır; Graph gecikmesi ve eksik cihaz/risk bilgileri sonucu etkiler.");
    }
}
