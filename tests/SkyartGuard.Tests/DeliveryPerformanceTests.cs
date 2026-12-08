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
        await using var db=Database();var store=new PgStore(db);var original=await store.Settings(default);
        var now=DateTimeOffset.UtcNow;var date=OperationPolicy.Local(now).Date.AddDays(4);
        var recipient=$"pause-{Guid.NewGuid():N}@example.com";
        var license=new LicenseSchedule{RenewalDay=date.Day,Recipients=[recipient]};
        try{
            Assert.True(await store.SaveSettings(original with{LicenseMonitoringEnabled=true,Licenses=[license],Digests=[]},"test",default));
            await store.Schedule(now,default);
            var found=await store.DeliveryHistory(1,25,"Pending",recipient,false,default);
            var message=Assert.Single(found.Items);Assert.True(await store.DeliveryPending(message.Id,default));
            var settings=await store.Settings(default);
            Assert.True(await store.SaveSettings(settings with{LicenseMonitoringEnabled=false},"test",default));
            Assert.False(await store.DeliveryPending(message.Id,default));
            await store.Schedule(now,default);
            Assert.Single((await store.DeliveryHistory(1,25,"Paused",recipient,false,default)).Items);
            settings=await store.Settings(default);
            Assert.True(await store.SaveSettings(settings with{LicenseMonitoringEnabled=true},"test",default));
            await store.Schedule(now,default);
            Assert.True(await store.DeliveryPending(message.Id,default));
            await store.FinishDelivery(message.Id,true,null,default);
            var sent=Assert.Single((await store.DeliveryHistory(1,25,"Sent",recipient,false,default)).Items);
            Assert.NotNull(sent.SentAt);Assert.Equal(1,sent.Attempts);
            Assert.Empty((await store.DeliveryHistory(1,25,"Sent",recipient,true,default)).Items);
        }finally{var current=await store.Settings(default);await store.SaveSettings(original with{Version=current.Version},"restore",default);}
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
        await store.SaveBatch("performance-"+tenant,now,history,default);
        await store.SaveBatch("other-"+tenant,now,[Log("other",1,50126) with{TenantId=Guid.NewGuid()}],default);
        var selected=await store.DetectionHistory(tenant,settings,now,default);
        Assert.Equal(4,selected.Count); // three recent events, one historical observation instead of 10,000.
        var engine=new DetectionEngine();
        var expected=engine.Detect(history,settings,now).OrderBy(i=>i.Fingerprint).ToArray();
        var actual=engine.Detect(selected,settings,now).OrderBy(i=>i.Fingerprint).ToArray();
        Assert.Equal(expected.Select(i=>(i.Fingerprint,i.Count,i.HighConfidence)),actual.Select(i=>(i.Fingerprint,i.Count,i.HighConfidence)));
        Assert.All(selected,x=>Assert.Equal(tenant,x.TenantId));
        Assert.Empty(await store.DetectionHistory(tenant,settings with{Rules=[]},now,default));
    }
}
