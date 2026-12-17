using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using SkyartGuard.Core;
using SkyartGuard.Infrastructure;
using SkyartGuard.Service;
namespace SkyartGuard.Tests;
public sealed class FailureTests
{
    [Theory]
    [InlineData(1, null, 18, true)]
    [InlineData(1, null, 19, false)]
    [InlineData(2, 18, 18, true)]
    [InlineData(2, 18, 19, false)]
    [InlineData(2, null, 18, false)]
    public void BinaryBackupRequiresCompatiblePostgres(int format, int? source, int target, bool allowed)
    {
        var manifest = new Recovery.Manifest(format, 5, Guid.NewGuid(), "test", DateTimeOffset.UtcNow, [], source);
        if (allowed) Recovery.ValidatePostgresCompatibility(manifest, target);
        else Assert.Throws<InvalidDataException>(() => Recovery.ValidatePostgresCompatibility(manifest, target));
    }
    [Fact]
    public async Task ExistingWorkFilesAndFinalBackupAreNeverDeletedOnFailure()
    {
        string dir = Path.Combine(Path.GetTempPath(), "sg-failure-" + Guid.NewGuid()); Directory.CreateDirectory(dir);
        var ct = TestContext.Current.CancellationToken;
        try {
            string clear = Path.Combine(dir,"restore.zip"), encrypted = Path.Combine(dir,"source.sgbackup");
            await File.WriteAllTextAsync(clear, "existing-work-must-remain", ct);
            await File.WriteAllTextAsync(encrypted, "not-a-backup", ct);
            await Assert.ThrowsAsync<InvalidDataException>(() => Recovery.Restore("", "new_target", "owner", Guid.NewGuid(), encrypted, "valid-test-password", dir, ct));
            Assert.Equal("existing-work-must-remain", await File.ReadAllTextAsync(clear, ct));
            string database = Environment.GetEnvironmentVariable("SKYART_TEST_DATABASE") ?? throw new InvalidOperationException("Isolated DB required.");
            string final = Path.Combine(dir,"existing.sgbackup"); await File.WriteAllTextAsync(final, "old-final", ct);
            await Assert.ThrowsAsync<IOException>(() => Recovery.Backup(database, Guid.NewGuid(), dir, final, "valid-test-password", dir, ct));
            Assert.Equal("old-final", await File.ReadAllTextAsync(final, ct));
            Assert.Empty(Directory.GetFiles(dir,"*.partial-*"));
            Assert.False(File.Exists(Path.Combine(dir,"backup.zip")));
            string verify=Path.Combine(dir,"verify.zip"); await File.WriteAllTextAsync(verify,"previous-verification",ct);
            string unpublished=Path.Combine(dir,"must-not-publish.sgbackup");
            await Assert.ThrowsAsync<IOException>(() => Recovery.Backup(database, Guid.NewGuid(), dir, unpublished, "valid-test-password", dir, ct));
            Assert.False(File.Exists(unpublished)); Assert.Empty(Directory.GetFiles(dir,"*.partial-*"));
            Assert.Equal("previous-verification", await File.ReadAllTextAsync(verify,ct));
            File.Delete(verify);
            await File.WriteAllTextAsync(Path.Combine(dir,"backup.zip"), "old-stage", ct);
            await Assert.ThrowsAsync<IOException>(() => Recovery.Backup(database, Guid.NewGuid(), dir, final, "valid-test-password", dir, ct));
            Assert.Equal("old-stage", await File.ReadAllTextAsync(Path.Combine(dir,"backup.zip"), ct));
        } finally { Directory.Delete(dir,true); }
    }
    [Fact]
    public async Task CancelledEncryptionDoesNotLeaveAnOutput()
    {
        string dir=Path.Combine(Path.GetTempPath(),"sg-cancel-"+Guid.NewGuid()); Directory.CreateDirectory(dir);
        try {
            string input=Path.Combine(dir,"input"), output=Path.Combine(dir,"output");
            await File.WriteAllTextAsync(input,"test-data",TestContext.Current.CancellationToken);
            using var cancel=new CancellationTokenSource(); cancel.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>Recovery.Encrypt(input,output,"valid-test-password",cancel.Token));
            Assert.False(File.Exists(output));
        } finally {Directory.Delete(dir,true);}
    }
    [Fact]
    public async Task DeliveryQueueFailureDoesNotFaultWorkerOrSendMail()
    {
        var store=DispatchProxy.Create<IStore, StoreProxy>(); var proxy=(StoreProxy)(object)store;
        var observed=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        proxy.InvokeMethod=m => m.Name switch {
            "Schedule" => Task.CompletedTask,
            "Deliveries" => Fail(),
            _ => throw new InvalidOperationException("Unexpected store call: "+m.Name)
        };
        Task<IReadOnlyList<Delivery>> Fail() { observed.TrySetResult(); return Task.FromException<IReadOnlyList<Delivery>>(new NpgsqlException("isolated failure")); }
        var sender=new NoSend();
        using var worker=new DeliveryWorker(store,sender,new GuardConnectionOptions(),new HealthState {CollectorLeaseAcquired=true},NullLogger<DeliveryWorker>.Instance);
        await worker.StartAsync(TestContext.Current.CancellationToken);
        await observed.Task.WaitAsync(TimeSpan.FromSeconds(5),TestContext.Current.CancellationToken);
        await worker.StopAsync(TestContext.Current.CancellationToken);
        Assert.False(worker.ExecuteTask!.IsFaulted); Assert.Equal(0,sender.Count);
    }
    public class StoreProxy : DispatchProxy
    {
        public Func<MethodInfo,object?> InvokeMethod {get;set;}= _=>throw new NotImplementedException();
        protected override object? Invoke(MethodInfo? targetMethod,object?[]? args)=>InvokeMethod(targetMethod!);
    }
    sealed class NoSend : INotificationSender
    {
        public int Count {get;private set;} public bool BackupConfigured=>false;
        public Task Send(Delivery delivery,CancellationToken ct) { Count++; throw new InvalidOperationException("Must not send."); }
    }
}
