using Npgsql;
using SkyartGuard.Core;
using SkyartGuard.Infrastructure;
using SkyartGuard.Service;
namespace SkyartGuard.Tests;
public sealed class WatchdogTests
{
    [Fact]
    public void SnapshotSeparatesServiceCollectionAndDeliveryHealth()
    {
        var now=DateTimeOffset.UtcNow;
        var health=new HealthState {CollectorLeaseAcquired=true,LastCollection=now,LastDetection=now,LastDeliveryCycle=now};
        var settings=new MonitorSettings();
        var healthy=HealthReporter.Evaluate(now,settings,health,new(0,null,0));
        Assert.True(healthy.DatabaseAvailable && healthy.CollectionHealthy && healthy.DetectionHealthy && healthy.DeliveryHealthy && healthy.DeliveryLoopHealthy);
        Assert.False(HealthReporter.Evaluate(now,settings,health,null).DatabaseAvailable);
        Assert.False(HealthReporter.Evaluate(now,settings,health,new(1,now.AddMinutes(-11),0)).DeliveryHealthy);
        Assert.False(HealthReporter.Evaluate(now,settings,health,new(0,null,1)).DeliveryHealthy);
        health.LastDeliveryCycle=now.AddMinutes(-3);
        Assert.False(HealthReporter.Evaluate(now,settings,health,new(0,null,0)).DeliveryLoopHealthy);
        health.LastError="signins: GraphFailure HTTP 403";
        Assert.False(HealthReporter.Evaluate(now,settings,health,new(0,null,0)).CollectionHealthy);
        health.LastError=null;health.LastCollection=now.AddMinutes(-16);
        Assert.False(HealthReporter.Evaluate(now,settings,health,new(0,null,0)).CollectionHealthy);
    }
    [Fact]
    public async Task OperationalProbeReadsMailMetadataWithoutClaimingOrSending()
    {
        var ct=TestContext.Current.CancellationToken;
        string cs=Environment.GetEnvironmentVariable("SKYART_TEST_DATABASE")??throw new InvalidOperationException("Isolated DB required.");
        await using var db=NpgsqlDataSource.Create(cs);var store=new PgStore(db);
        var before=await store.OperationalStatus(ct); Guid pending=Guid.NewGuid(),failed=Guid.NewGuid();
        await using var c=await db.OpenConnectionAsync(ct);
        try{
            await using(var q=new NpgsqlCommand("""
                INSERT INTO outbox(id,incident_id,recipient,backup,subject,body,status,created_at,updated_at,error)
                VALUES(@p,@zero,'watchdog-test@example.com',false,'test','test','Pending',now()-interval '11 minutes',now(),NULL),
                      (@f,@zero,'watchdog-test@example.com',false,'test','test','Failed',now(),now(),'GraphFailure')
                """,c)){
                q.Parameters.AddWithValue("p",pending);q.Parameters.AddWithValue("f",failed);q.Parameters.AddWithValue("zero",Guid.Empty);await q.ExecuteNonQueryAsync(ct);
            }
            var result=await store.OperationalStatus(ct);
            Assert.Equal(before.PendingMail+1,result.PendingMail);Assert.Equal(before.RecentFailedMail+1,result.RecentFailedMail);
            Assert.True(result.OldestPendingMail<DateTimeOffset.UtcNow.AddMinutes(-10));
            await using var status=new NpgsqlCommand("SELECT status FROM outbox WHERE id=@id",c);status.Parameters.AddWithValue("id",pending);
            Assert.Equal("Pending",await status.ExecuteScalarAsync(ct));
        }finally{
            await using var clean=new NpgsqlCommand("DELETE FROM outbox WHERE id=@p OR id=@f",c);clean.Parameters.AddWithValue("p",pending);clean.Parameters.AddWithValue("f",failed);await clean.ExecuteNonQueryAsync(ct);
        }
    }
}
