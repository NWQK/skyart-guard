using Npgsql;
using SkyartGuard.Infrastructure;
using SkyartGuard.Core;
namespace SkyartGuard.Tests;
public sealed class RecoveryTests
{
    static CancellationToken Ct => TestContext.Current.CancellationToken;
    [Fact]
    public async Task AuthenticatedEncryption_RejectsTamperingWrongPasswordAndOverwrite()
    {
        string dir = Path.Combine(Path.GetTempPath(), "sg-crypto-" + Guid.NewGuid()); Directory.CreateDirectory(dir);
        try
        {
            string source = Path.Combine(dir, "source"), backup = Path.Combine(dir, "backup"), output = Path.Combine(dir, "output");
            byte[] data = System.Security.Cryptography.RandomNumberGenerator.GetBytes(300000); await File.WriteAllBytesAsync(source, data, Ct);
            await Recovery.Encrypt(source, backup, "test-backup-password", Ct);
            await Recovery.Decrypt(backup, output, "test-backup-password", Ct); Assert.Equal(data, await File.ReadAllBytesAsync(output, Ct)); File.Delete(output);
            await Assert.ThrowsAsync<IOException>(() => Recovery.Encrypt(source, backup, "test-backup-password", Ct)); Assert.True(File.Exists(backup));
            await Assert.ThrowsAsync<InvalidDataException>(() => Recovery.Decrypt(backup, output, "wrong-backup-password", Ct)); Assert.False(File.Exists(output));
            using (var stream = File.Open(backup, FileMode.Open, FileAccess.ReadWrite)) { stream.Position = 100; int value = stream.ReadByte(); stream.Position = 100; stream.WriteByte((byte)(value ^ 1)); }
            await Assert.ThrowsAsync<InvalidDataException>(() => Recovery.Decrypt(backup, output, "test-backup-password", Ct)); Assert.False(File.Exists(output));
        }
        finally { Directory.Delete(dir, true); }
    }
    [Fact]
    public async Task FullDatabaseBackup_RestoresOnlyToNewTargetAndFreezesOperations()
    {
        string cs = Environment.GetEnvironmentVariable("SKYART_TEST_DATABASE") ?? throw new InvalidOperationException("Isolated database required.");
        string target = "sg_restore_" + Guid.NewGuid().ToString("N"), work = Path.Combine(Path.GetTempPath(), target); Directory.CreateDirectory(work);
        string backupWork = Path.Combine(work, "backup"), restoreWork = Path.Combine(work, "restore"); Directory.CreateDirectory(backupWork); Directory.CreateDirectory(restoreWork);
        var tenant = Guid.Parse("11111111-1111-4111-8111-111111111111");
        await using var original = new NpgsqlConnection(cs); await original.OpenAsync(Ct);
        await using var who = new NpgsqlCommand("SELECT current_user", original); string owner = (string)(await who.ExecuteScalarAsync(Ct))!;
        try
        {
            string file = Path.Combine(work, "test.sgbackup");
            await Recovery.Backup(cs, tenant, work, file, "database-backup-password", backupWork, Ct);
            await Recovery.Restore(cs, target, owner, tenant, file, "database-backup-password", restoreWork, Ct);
            var copy = new NpgsqlConnectionStringBuilder(cs) { Database = target };
            await using var restored = NpgsqlDataSource.Create(copy.ConnectionString); var store = new PgStore(restored); await store.Initialize(Ct);
            var settings = await store.Settings(Ct); Assert.True(settings.EmergencyStop); Assert.All(settings.Rules, r => Assert.Equal(ResponseMode.Observe, r.Mode));
            await using var c = await restored.OpenConnectionAsync(Ct);
            await using var q = new NpgsqlCommand("SELECT (SELECT count(*) FROM actions WHERE status='Pending')+(SELECT count(*) FROM outbox WHERE status='Pending')", c); Assert.Equal(0L, await q.ExecuteScalarAsync(Ct));
            await using var before = new NpgsqlCommand("SELECT count(*) FROM signins", original); await using var after = new NpgsqlCommand("SELECT count(*) FROM signins", c); Assert.Equal(await before.ExecuteScalarAsync(Ct), await after.ExecuteScalarAsync(Ct));
            Directory.CreateDirectory(Path.Combine(work, "retry"));
            var ex = await Assert.ThrowsAsync<PostgresException>(() => Recovery.Restore(cs, target, owner, tenant, file, "database-backup-password", Path.Combine(work, "retry"), Ct));
            Assert.Equal("42P04", ex.SqlState);
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{target}\" WITH (FORCE)", original); await drop.ExecuteNonQueryAsync(Ct);
            Directory.Delete(work, true);
        }
    }
}
