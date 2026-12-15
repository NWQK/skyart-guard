using SkyartGuard.Core;
using SkyartGuard.Infrastructure;
using Npgsql;
namespace SkyartGuard.Tests;

public class OperationTests
{
    [Theory]
    [InlineData(2028, 2, 31, 29)]
    [InlineData(2027, 2, 31, 28)]
    [InlineData(2026, 4, 31, 30)]
    public void ShortMonth_UsesLastDay(int year, int month, int day, int expected) => Assert.Equal(expected, OperationPolicy.RenewalDate(year, month, day).Day);
    [Fact]
    public void License_CrossesYearAndUsesTurkeyMidnight()
    {
        var s = new LicenseSchedule { RenewalDay = 3 };
        var due = Assert.Single(OperationPolicy.LicenseDue(s, DateTimeOffset.Parse("2026-12-26T21:00:00Z")));
        Assert.Equal("2027-01", due.Period); Assert.Equal(7, due.Threshold);
        due = Assert.Single(OperationPolicy.LicenseDue(s, DateTimeOffset.Parse("2026-12-29T10:00:00Z")));
        Assert.Equal(5, due.Threshold);
        Assert.Empty(OperationPolicy.LicenseDue(s with { Enabled = false }, DateTimeOffset.Parse("2026-12-29T10:00:00Z")));
    }
    [Fact]
    public void Digest_UsesCompleteDailyAndWeeklyPeriods()
    {
        var now = DateTimeOffset.Parse("2026-12-07T05:30:00Z"); // Monday 08:30 Turkey, before 09:00.
        var daily = OperationPolicy.DigestWindow(new() { Hour = 9 }, now);
        Assert.Equal(DateTimeOffset.Parse("2026-12-06T06:00:00Z"), daily.To);
        var weekly = OperationPolicy.DigestWindow(new() { Weekly = true, Hour = 9 }, now);
        Assert.Equal(DateTimeOffset.Parse("2026-11-30T06:00:00Z"), weekly.To);
        Assert.Equal(TimeSpan.FromDays(7), weekly.To - weekly.From);
    }
    [Fact]
    public void ScopedDigest_NeverIncludesMixedAccountsOrGlobalIncident()
    {
        var now = DateTimeOffset.UtcNow;
        var i = new Incident { Fingerprint = "test", UserIds = ["a", "b"], LastSeen = now };
        var s = new DigestSchedule { UserIds = ["a"] };
        Assert.False(OperationPolicy.InDigest(i, s, now.AddDays(-1), now.AddSeconds(1)));
        Assert.False(OperationPolicy.InDigest(i with { UserIds = [] }, s, now.AddDays(-1), now.AddSeconds(1)));
        Assert.True(OperationPolicy.InDigest(i with { UserIds = ["a"] }, s, now.AddDays(-1), now.AddSeconds(1)));
    }
    [Fact]
    public void Settings_RejectBadSchedules()
    {
        Assert.Throws<ArgumentException>(() => new MonitorSettings { Licenses = [new() { RenewalDay = 32, Recipients = ["it@example.com"] }] }.Validate());
        Assert.Throws<ArgumentException>(() => new MonitorSettings { Digests = [new() { Hour = 24, Recipients = ["it@example.com"] }] }.Validate());
        Assert.Throws<ArgumentException>(() => new MonitorSettings { EscalationRecipients = ["bad address"] }.Validate());
    }
    [Fact]
    public async Task DurableSchedules_DeduplicateCatchUpCancelRenewedAndPreserveAssignment()
    {
        var cs = Environment.GetEnvironmentVariable("SKYART_TEST_DATABASE") ?? throw new InvalidOperationException("Isolated DB required.");
        await using var db = NpgsqlDataSource.Create(cs);
        var store = new PgStore(db);
        var original = await store.Settings(TestContext.Current.CancellationToken);
        var today = OperationPolicy.Local(DateTimeOffset.UtcNow).Date;
        var dueDate = today.AddDays(5);
        var license = new LicenseSchedule { RenewalDay = dueDate.Day, Recipients = ["purchase@example.com"] };
        var settings = original with { LicenseMonitoringEnabled = true, Licenses = [license], Digests = [], EscalationRecipients = ["escalation@example.com"] };
        Assert.True(await store.SaveSettings(settings, "test", TestContext.Current.CancellationToken));
        try
        {
            var seven = OperationPolicy.Utc(dueDate.AddDays(-7).AddHours(10));
            var five = OperationPolicy.Utc(dueDate.AddDays(-5).AddHours(10));
            await store.Schedule(seven, TestContext.Current.CancellationToken);
            await store.Schedule(five, TestContext.Current.CancellationToken);
            await store.Schedule(five, TestContext.Current.CancellationToken);
            await using var c = await db.OpenConnectionAsync(TestContext.Current.CancellationToken);
            await using (var q = new NpgsqlCommand("SELECT count(*) FROM outbox WHERE event_key LIKE @prefix AND status='Pending'", c))
            {
                q.Parameters.AddWithValue("prefix", $"license:{license.Id}:%");
                Assert.Equal(1L, await q.ExecuteScalarAsync(TestContext.Current.CancellationToken));
            }
            await store.MarkRenewed(license.Id, dueDate.ToString("yyyy-MM"), "test", TestContext.Current.CancellationToken);
            await store.Schedule(five.AddDays(1), TestContext.Current.CancellationToken);
            await using (var q = new NpgsqlCommand("SELECT count(*) FROM outbox WHERE event_key LIKE @prefix AND status='Pending'", c))
            {
                q.Parameters.AddWithValue("prefix", $"license:{license.Id}:%");
                Assert.Equal(0L, await q.ExecuteScalarAsync(TestContext.Current.CancellationToken));
            }
            var now = DateTimeOffset.UtcNow;
            var incident = new Incident { Fingerprint = Guid.NewGuid().ToString(), RuleName = "assignment test", LastSeen = now, FirstSeen = now, UpdatedAt = now };
            await store.UpsertIncident(incident, 30, settings with { Routes = [] }, TestContext.Current.CancellationToken);
            await store.AssignIncident(incident.Id, new("owner@example.com", now.AddHours(-1)), "test", TestContext.Current.CancellationToken);
            await store.UpsertIncident(incident with { LastSeen = now.AddMinutes(1) }, 30, settings with { Routes = [] }, TestContext.Current.CancellationToken);
            Assert.Equal("owner@example.com", (await store.Incident(incident.Id, TestContext.Current.CancellationToken))!.Assignee);
            await store.Schedule(now, TestContext.Current.CancellationToken); await store.Schedule(now, TestContext.Current.CancellationToken);
            await using (var q = new NpgsqlCommand("SELECT count(*) FROM outbox WHERE event_key LIKE @prefix", c))
            {
                q.Parameters.AddWithValue("prefix", $"overdue:{incident.Id}:%");
                Assert.Equal(1L, await q.ExecuteScalarAsync(TestContext.Current.CancellationToken));
            }
        }
        finally
        {
            var current = await store.Settings(TestContext.Current.CancellationToken);
            await store.SaveSettings(original with { Version = current.Version }, "test-restore", TestContext.Current.CancellationToken);
        }
    }
    [Fact]
    public async Task DigestOutbox_IsScopedAndOncePerPeriod()
    {
        var cs = Environment.GetEnvironmentVariable("SKYART_TEST_DATABASE") ?? throw new InvalidOperationException("Isolated DB required.");
        await using var db = NpgsqlDataSource.Create(cs);
        var store = new PgStore(db);
        var original = await store.Settings(TestContext.Current.CancellationToken);
        var now = DateTimeOffset.UtcNow;
        var digest = new DigestSchedule { Recipients = ["manager-scope@example.com"], UserIds = ["scope-user"], Kinds = [RuleKind.NewDevice] };
        var window = OperationPolicy.DigestWindow(digest, now);
        var at = window.From.AddHours(1);
        var good = new Incident { Fingerprint = Guid.NewGuid().ToString(), UserIds = ["scope-user"], RuleName = "Allowed scoped event", Kind = RuleKind.NewDevice, LastSeen = at, FirstSeen = at, UpdatedAt = at };
        await store.UpsertIncident(good, 30, original with { Routes = [] }, TestContext.Current.CancellationToken);
        await store.UpsertIncident(good with { Id = Guid.NewGuid(), Fingerprint = Guid.NewGuid().ToString(), UserIds = ["scope-user", "private-user"], RuleName = "Must never appear" }, 30, original with { Routes = [] }, TestContext.Current.CancellationToken);
        Assert.True(await store.SaveSettings(original with { Digests = [digest], Licenses = [] }, "test", TestContext.Current.CancellationToken));
        try
        {
            await store.Schedule(now, TestContext.Current.CancellationToken); await store.Schedule(now, TestContext.Current.CancellationToken);
            await using var c = await db.OpenConnectionAsync(TestContext.Current.CancellationToken);
            await using var q = new NpgsqlCommand("SELECT body FROM outbox WHERE event_key=@key", c);
            q.Parameters.AddWithValue("key", $"digest:{digest.Id}:{window.Key}");
            await using var r = await q.ExecuteReaderAsync(TestContext.Current.CancellationToken);
            Assert.True(await r.ReadAsync(TestContext.Current.CancellationToken));
            var body = r.GetString(0);
            Assert.Contains("Allowed scoped event", body);
            Assert.DoesNotContain("Must never appear", body);
            Assert.False(await r.ReadAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            var current = await store.Settings(TestContext.Current.CancellationToken);
            await store.SaveSettings(original with { Version = current.Version }, "test-restore", TestContext.Current.CancellationToken);
        }
    }

}
