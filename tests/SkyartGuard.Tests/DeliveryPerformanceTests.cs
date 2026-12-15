using Npgsql;
using SkyartGuard.Core;
using SkyartGuard.Infrastructure;
namespace SkyartGuard.Tests;
public class DeliveryPerformanceTests
{
    static NpgsqlDataSource Database() => NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("SKYART_TEST_DATABASE") ?? throw new InvalidOperationException("Isolated test DB required."));
    [Fact]
    public async Task LicenseGlobalSwitch_PausesAndResumesOnlyCurrentReminder()
    {
        await using var db=Database();var store=new PgStore(db);var original=await store.Settings(TestContext.Current.CancellationToken);
        var now=DateTimeOffset.UtcNow;var date=OperationPolicy.Local(now).Date.AddDays(4);
        var recipient=$"pause-{Guid.NewGuid():N}@example.com";
        var license=new LicenseSchedule{RenewalDay=date.Day,Recipients=[recipient]};
        try{
            Assert.True(await store.SaveSettings(original with{LicenseMonitoringEnabled=true,Licenses=[license],Digests=[]},"test",TestContext.Current.CancellationToken));
            await store.Schedule(now,TestContext.Current.CancellationToken);
            var found=await store.DeliveryHistory(1,25,"Pending",recipient,false,TestContext.Current.CancellationToken);
            var message=Assert.Single(found.Items);Assert.True(await store.DeliveryPending(message.Id,TestContext.Current.CancellationToken));
            var settings=await store.Settings(TestContext.Current.CancellationToken);
            Assert.True(await store.SaveSettings(settings with{LicenseMonitoringEnabled=false},"test",TestContext.Current.CancellationToken));
            Assert.False(await store.DeliveryPending(message.Id,TestContext.Current.CancellationToken));
            await store.Schedule(now,TestContext.Current.CancellationToken);
            Assert.Single((await store.DeliveryHistory(1,25,"Paused",recipient,false,TestContext.Current.CancellationToken)).Items);
            settings=await store.Settings(TestContext.Current.CancellationToken);
            Assert.True(await store.SaveSettings(settings with{LicenseMonitoringEnabled=true},"test",TestContext.Current.CancellationToken));
            await store.Schedule(now,TestContext.Current.CancellationToken);
            Assert.True(await store.DeliveryPending(message.Id,TestContext.Current.CancellationToken));
            await store.FinishDelivery(message.Id,true,null,TestContext.Current.CancellationToken);
            var sent=Assert.Single((await store.DeliveryHistory(1,25,"Sent",recipient,false,TestContext.Current.CancellationToken)).Items);
            Assert.NotNull(sent.SentAt);Assert.Equal(1,sent.Attempts);
            Assert.Empty((await store.DeliveryHistory(1,25,"Sent",recipient,true,TestContext.Current.CancellationToken)).Items);
        }finally{var current=await store.Settings(TestContext.Current.CancellationToken);await store.SaveSettings(original with{Version=current.Version},"restore",TestContext.Current.CancellationToken);}
    }
    [Fact]
    public async Task SqlDetectionSelection_MatchesEngineAndCompactsBaseline()
    {
        await using var db=Database();var store=new PgStore(db);var tenant=Guid.NewGuid();var now=DateTimeOffset.UtcNow;
        var settings=new MonitorSettings { Rules=[
            new(){Kind=RuleKind.NewDevice,Name="new",WindowMinutes=60},
            new(){Kind=RuleKind.FailedUser,Name="failed",WindowMinutes=10,Threshold=2},
            new(){Kind=RuleKind.SuccessAfterFailures,Name="success",WindowMinutes=10,Threshold=2}
        ]};
        SignInLog Log(string id,int minutes,int code,string device="known")=>new(){Id=id,TenantId=tenant,UserId="account",UserName="user@example.com",OccurredAt=now.AddMinutes(-minutes),ErrorCode=code,DeviceId=device};
        var history=Enumerable.Range(0,10000).Select(n=>Log("history-"+n,120+n,0)).ToList();
        history.AddRange([Log("fail1",5,50126),Log("fail2",4,50126),Log("success",2,0,"new-device") with {Risk="high"}]);
        await store.SaveBatch("performance-"+tenant,now,history,TestContext.Current.CancellationToken);
        await store.SaveBatch("other-"+tenant,now,[Log("other",1,50126) with{TenantId=Guid.NewGuid()}],TestContext.Current.CancellationToken);
        var selected=await store.DetectionHistory(tenant,settings,now,TestContext.Current.CancellationToken);
        Assert.Equal(4,selected.Count); // three recent events, one historical observation instead of 10,000.
        var engine=new DetectionEngine();
        var expected=engine.Detect(history,settings,now).OrderBy(i=>i.Fingerprint).ToArray();
        var actual=engine.Detect(selected,settings,now).OrderBy(i=>i.Fingerprint).ToArray();
        Assert.Equal(expected.Select(i=>(i.Fingerprint,i.Count,i.HighConfidence)),actual.Select(i=>(i.Fingerprint,i.Count,i.HighConfidence)));
        Assert.All(selected,x=>Assert.Equal(tenant,x.TenantId));
        Assert.Empty(await store.DetectionHistory(tenant,settings with{Rules=[]},now,TestContext.Current.CancellationToken));
    }
}
