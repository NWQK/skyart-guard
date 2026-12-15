namespace SkyartGuard.Core;
public sealed record DependencyComponent(string Ecosystem, string Name, string Version, bool Direct, bool BuildOnly = false);
public sealed record DependencyStatus(DependencyComponent Component, string? Latest, bool UpdateAvailable, string? Error);
public sealed record DependencyFinding(string AdvisoryId, string Package, string Version, string Ecosystem, string Severity, string Summary, string Url);
public sealed record DependencyReport(DateTimeOffset CheckedAt, bool VulnerabilityScanComplete, IReadOnlyList<DependencyStatus> Packages, IReadOnlyList<DependencyFinding> Findings, string[] Errors);
public interface IDependencyChecker { Task<DependencyReport> Check(CancellationToken ct); }
