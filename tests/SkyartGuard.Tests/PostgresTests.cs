using Npgsql;
using SkyartGuard.Core;
using SkyartGuard.Infrastructure;
namespace SkyartGuard.Tests;

public class PostgresTests
{
    [Fact]
    public async Task AtomicIngestion_ConflictAndRollbackAndSettingsConcurrency()
    {
        string? cs = Environment.GetEnvironmentVariable("SKYART_TEST_DATABASE");
        if (string.IsNullOrEmpty(cs))
            throw new InvalidOperationException("Set SKYART_TEST_DATABASE to an isolated migrated PostgreSQL database.");
        await using var db = NpgsqlDataSource.Create(cs);
        var store = new PgStore(db);
        await store.Initialize(default);
        var tenant = Guid.NewGuid();
        string stream = "test-" + tenant;
        var end = DateTimeOffset.UtcNow;
        var item = new SignInLog { Id = "record ' ; DROP TABLE signins; --", TenantId = tenant, OccurredAt = end.AddMinutes(-1), UserId = "test", ErrorCode = 50126 };
        Assert.Equal(1, await store.SaveBatch(stream, end, [item], default));
        Assert.Equal(0, await store.SaveBatch(stream, end.AddSeconds(1), [item], default));
        Assert.Equal(end.AddSeconds(1).ToUnixTimeMilliseconds(), (await store.Checkpoint(stream, default))!.Value.ToUnixTimeMilliseconds());
        var fresh = item with
        {
            Id = "fresh-" + Guid.NewGuid()
        };
        await Assert.ThrowsAsync<PostgresException>(() => store.SaveBatch(stream, end.AddMinutes(10), [fresh, item with { Id = "bad-" + Guid.NewGuid(), Category = null! }], default));
        Assert.Equal(1, await store.SaveBatch(stream, end.AddSeconds(1), [fresh], default));
        // Invalid tenant must fail before either logs or checkpoint are committed.
        await Assert.ThrowsAsync<ArgumentException>(() => store.SaveBatch(stream, end.AddMinutes(10), [item with { Id = "invalid", TenantId = Guid.Empty }], default));
        Assert.Equal(end.AddSeconds(1).ToUnixTimeMilliseconds(), (await store.Checkpoint(stream, default))!.Value.ToUnixTimeMilliseconds());
        var settings = await store.Settings(default);
        Assert.True(await store.SaveSettings(settings, "test", default));
        Assert.False(await store.SaveSettings(settings, "test", default));
    }

    [Fact]
    public async Task FiftyThousandRecords_AreBatchedAndDeduplicated()
    {
        string cs = Environment.GetEnvironmentVariable("SKYART_TEST_DATABASE") ?? throw new InvalidOperationException("Isolated test database required.");
        await using var db = NpgsqlDataSource.Create(cs);
        var store = new PgStore(db);
        var tenant = Guid.NewGuid();
        var end = DateTimeOffset.UtcNow;
        var logs = Enumerable.Range(0, 50000).Select(n => new SignInLog { Id = $"load:{n}", TenantId = tenant, UserId = $"account-{n % 50}", UserName = $"load-{n % 50}@example.com", OccurredAt = end.AddSeconds(-n % 600), ErrorCode = 50126, Ip = "192.0.2.100" }).ToArray();
        Assert.Equal(50000, await store.SaveBatch("load-" + tenant, end, logs, default));
        Assert.Equal(0, await store.SaveBatch("load-" + tenant, end, logs, default));
    }

    [Fact]
    public async Task RestrictedRuntimeRole_CanWriteButCannotChangeSchemaOrDeleteAudit()
    {
        var cs=Environment.GetEnvironmentVariable("SKYART_TEST_DATABASE")??throw new InvalidOperationException("Test database required.");
        await using var owner=NpgsqlDataSource.Create(cs);
        var role="ci_app_"+Guid.NewGuid().ToString("N");
        var database=new NpgsqlConnectionStringBuilder(cs).Database;
        string quotedDatabase=new NpgsqlCommandBuilder().QuoteIdentifier(database!);
        await using(var c=await owner.OpenConnectionAsync())
        await using(var q=new NpgsqlCommand($"CREATE ROLE {role} LOGIN PASSWORD 'isolated-test-password-only'; GRANT CONNECT ON DATABASE {quotedDatabase} TO {role}; GRANT USAGE ON SCHEMA public TO {role}; GRANT SELECT ON schema_versions TO {role}; GRANT SELECT,INSERT ON signins,audit TO {role}; GRANT SELECT,INSERT,UPDATE ON configuration,checkpoints,incidents,actions,outbox,dispatch_keys,license_renewals TO {role}; GRANT EXECUTE ON FUNCTION guard_cleanup(integer,integer) TO {role};",c))
            await q.ExecuteNonQueryAsync();
        try
        {
            var builder=new NpgsqlConnectionStringBuilder(cs){Username=role,Password="isolated-test-password-only"};
            await using var runtime=NpgsqlDataSource.Create(builder.ConnectionString);
            var store=new PgStore(runtime);await store.Initialize(default);
            var settings=await store.Settings(default);var now=DateTimeOffset.UtcNow;var tenant=Guid.NewGuid();
            Assert.Equal(1,await store.SaveBatch("permission-"+tenant,now,[new SignInLog{Id="permission-record",TenantId=tenant,OccurredAt=now,ErrorCode=50126}],default));
            var i=new Incident{Fingerprint="permission-"+tenant,RuleName="permission-test",Severity=Severity.High,FirstSeen=now,LastSeen=now,UpdatedAt=now};
            Assert.True(await store.UpsertIncident(i,30,settings with{Routes=[new(){Name="test",Recipients=["it@example.com"]}]},default));
            await store.UpdateIncident(i.Id,IncidentStatus.Investigating,"test","test",default);
            await store.AssignIncident(i.Id,new("owner@example.com",DateTimeOffset.UtcNow.AddHours(1)),"test",default);
            await store.Schedule(DateTimeOffset.UtcNow,default);
            var pending=await store.Deliveries(default);Assert.NotEmpty(pending);
            await store.FinishDelivery(pending.First().Id,true,null,default);
            await store.Cleanup(settings,default);
            await using var conn=await runtime.OpenConnectionAsync();
            await using var forbidden=new NpgsqlCommand("DELETE FROM audit",conn);
            var ex=await Assert.ThrowsAsync<PostgresException>(()=>forbidden.ExecuteNonQueryAsync());Assert.Equal("42501",ex.SqlState);
            await using var ddl=new NpgsqlCommand("CREATE TABLE forbidden_runtime_table(id int)",conn);
            ex=await Assert.ThrowsAsync<PostgresException>(()=>ddl.ExecuteNonQueryAsync());Assert.Equal("42501",ex.SqlState);
        }
        finally
        {
            await using var c=await owner.OpenConnectionAsync();await using var q=new NpgsqlCommand($"DROP OWNED BY {role}; DROP ROLE {role};",c);await q.ExecuteNonQueryAsync();
        }
    }
}
