using SkyartGuard.Core;
namespace SkyartGuard.Tests;

public class EngineTests
{
    static readonly Guid Tenant = Guid.Parse("11111111-1111-4111-8111-111111111111");
    static readonly DateTimeOffset Now = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    static SignInLog Log(string id, string user = "a", int code = 50126, int minutes = -1, string? device = null) => new() { Id = id, TenantId = Tenant, UserId = user, UserName = user + "@example.com", ErrorCode = code, OccurredAt = Now.AddMinutes(minutes), DeviceId = device, Ip = "192.0.2.1" };
    static MonitorSettings Settings(RuleKind kind, int threshold = 2) => new() { Rules = [new() { Kind = kind, Threshold = threshold, Name = "Test", WindowMinutes = 10 }] };
    [Fact]
    public void FailedUser_GroupsByStableUserId()
    {
        var result = new DetectionEngine().Detect([Log("1"), Log("2"), Log("3", "b")], Settings(RuleKind.FailedUser), Now);
        var i = Assert.Single(result);
        Assert.Equal(["a"], i.UserIds);
        Assert.Equal(2, i.Count);
    }
    [Fact]
    public void Filter_ExcludesSuccessfulOldAndFuture()
    {
        var result = new DetectionEngine().Detect([Log("1"), Log("2", code: 0), Log("3", minutes: -11), Log("4", minutes: 1)], Settings(RuleKind.FailedUser), Now);
        Assert.Empty(result);
    }
    [Fact]
    public void OtherFailures_AreNotPasswordAttempts()
    {
        var result = new DetectionEngine().Detect([Log("1", code: 50076), Log("2", code: 53003)], Settings(RuleKind.FailedUser), Now);
        Assert.Empty(result);
    }
    [Fact]
    public void Spray_CountsDistinctAccounts()
    {
        var result = new DetectionEngine().Detect([Log("1"), Log("2"), Log("3", "b")], Settings(RuleKind.PasswordSpray), Now);
        Assert.Single(result);
    }
    [Fact]
    public void Spray_SingleTargetIsNotManyAccounts()
    {
        Assert.Empty(new DetectionEngine().Detect([Log("1"), Log("2")], Settings(RuleKind.PasswordSpray), Now));
    }
    [Fact]
    public void Devices_UnknownIdsAreNotDistinctDevices()
    {
        Assert.Empty(new DetectionEngine().Detect([Log("1", code: 0), Log("2", code: 0)], Settings(RuleKind.DeviceCount), Now));
    }
    [Fact]
    public void NewDevice_RequiresHistoricalBaseline()
    {
        Assert.Empty(new DetectionEngine().Detect([Log("1", code: 0, device: "new")], Settings(RuleKind.NewDevice), Now));
    }
    [Fact]
    public void NewDevice_HistoryProducesOneEvent()
    {
        var r = new DetectionEngine().Detect([Log("old", code: 0, minutes: -60, device: "known"), Log("new", code: 0, device: "new")], Settings(RuleKind.NewDevice), Now);
        Assert.Single(r);
    }
    [Fact]
    public void AutomaticResponse_RejectsOnlyFailedAttempts()
    {
        var settings = Settings(RuleKind.FailedUser) with
        {
            EmergencyStop = false
        };
        var rule = settings.Rules[0] with
        {
            Mode = ResponseMode.Automatic
        };
        var i = new DetectionEngine().Detect([Log("1"), Log("2")], settings, Now)[0];
        Assert.NotNull(DetectionEngine.ResponseBlock(i, rule, settings, "a", true));
    }
    [Fact]
    public void EmergencyStop_BlocksManualResponse()
    {
        var s = Settings(RuleKind.FailedUser);
        var i = new DetectionEngine().Detect([Log("1"), Log("2")], s, Now)[0];
        Assert.NotNull(DetectionEngine.ResponseBlock(i, s.Rules[0] with
        {
            Mode = ResponseMode.Approval
        }, s, "a", false));
    }
    [Fact]
    public void ProtectedAccount_BlocksResponse()
    {
        var s = Settings(RuleKind.FailedUser) with
        {
            EmergencyStop = false,
            ProtectedUserIds = ["a"]
        };
        var i = new DetectionEngine().Detect([Log("1"), Log("2")], s, Now)[0];
        Assert.NotNull(DetectionEngine.ResponseBlock(i, s.Rules[0] with
        {
            Mode = ResponseMode.Approval
        }, s, "a", false));
    }
    [Fact]
    public void ScopedRecipient_CannotReceiveMixedAccountIncident()
    {
        var i = new Incident { Fingerprint = "x", UserIds = ["a", "b"], Severity = Severity.Critical };
        var routes = new[] { new NotificationRoute { Name = "manager", UserIds = ["a"], Recipients = ["manager@example.com"] } };
        Assert.Empty(NotificationPolicy.Match(i, routes));
    }
    [Fact]
    public void BackupChannel_NeverContainsDetails()
    {
        var i = new Incident { Fingerprint = "x", Severity = Severity.Critical };
        var route = new NotificationRoute { Name = "backup", Recipients = ["it@example.net"], Backup = true, IncludeDetails = true };
        Assert.False(Assert.Single(NotificationPolicy.Match(i, [route])).Details);
    }
    [Fact]
    public void DuplicateRecipients_AreMerged()
    {
        var i = new Incident { Fingerprint = "x", Severity = Severity.Critical };
        var route = new NotificationRoute { Name = "it", Recipients = ["it@example.net"] };
        Assert.Single(NotificationPolicy.Match(i, [route, route]));
    }
    [Fact]
    public void Settings_RejectsNoForwardProgress()
    {
        Assert.Throws<ArgumentException>(() => (new MonitorSettings { MaxBatchMinutes = 5, OverlapMinutes = 5 }).Validate());
    }
    [Fact]
    public void Settings_RejectsInvalidEmail()
    {
        Assert.Throws<ArgumentException>(() => (new MonitorSettings { Routes = [new() { Name = "bad", Recipients = ["not an email"] }] }).Validate());
    }
[Fact]
    public void ScopedRule_OnlyCountsIncludedAccounts()
    {
        var settings=Settings(RuleKind.FailedUser);
        settings=settings with{Rules=[settings.Rules[0] with{IncludedUserIds=["a"]}]};
        var result=new DetectionEngine().Detect([Log("1"),Log("2"),Log("3","b"),Log("4","b")],settings,Now);
        Assert.Equal("a",Assert.Single(result).Subject);
    }
}
