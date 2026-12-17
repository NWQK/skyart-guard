using System.Data;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Npgsql;
using SkyartGuard.Core;
namespace SkyartGuard.Infrastructure;

// Only data from this fixed table set is imported. Backups never contain executable SQL.
public static partial class Recovery
{
    static readonly string[] Tables = ["configuration", "signins", "checkpoints", "incidents", "audit", "actions", "outbox", "dispatch_keys", "license_renewals", "dependency_health"];
    static readonly string[] Migrations = ["001_initial.sql", "002_operations.sql", "003_delivery_performance.sql", "004_dependency_health.sql", "005_panel_security.sql"];
    static readonly byte[] Magic = Encoding.ASCII.GetBytes("SGBACK01");
    const int HeaderSize = 56, MacSize = 32;
    public sealed record Manifest(int Format, int Schema, Guid Tenant, string Machine, DateTimeOffset At, string[] Tables, int? PostgresMajor = null);
    [GeneratedRegex("^[a-z][a-z0-9_]{0,62}$", RegexOptions.CultureInvariant)] private static partial Regex SafeName();

    public static void ValidatePostgresCompatibility(Manifest manifest, int targetMajor)
    {
        // RC.6 manifests had no server version; that release was validated only on PostgreSQL 18.
        int sourceMajor = manifest.Format == 1 ? 18 : manifest.PostgresMajor ?? 0;
        if (sourceMajor == 0 || sourceMajor != targetMajor)
            throw new InvalidDataException("Binary yedek için kaynak ve hedef PostgreSQL ana sürümü aynı olmalı. RC.6 yedekleri yalnız PostgreSQL 18'e alınır; sürüm geçişi DBA tarafından yapılmalıdır.");
    }
    public static async Task Migrate(NpgsqlConnection c, NpgsqlTransaction t, CancellationToken ct)
    {
        foreach (var name in Migrations)
        {
            using var stream = typeof(Recovery).Assembly.GetManifestResourceStream("SkyartGuard.Infrastructure." + name) ?? throw new InvalidOperationException("Migration missing.");
            using var reader = new StreamReader(stream);
            await using var q = new NpgsqlCommand(await reader.ReadToEndAsync(ct), c, t);
            await q.ExecuteNonQueryAsync(ct);
        }
    }
    static byte[] Key(string password, byte[] salt)
    {
        if (password.Length < 16) throw new ArgumentException("Yedek parolası en az 16 karakter olmalı.");
        return Rfc2898DeriveBytes.Pbkdf2(password, salt, 600000, HashAlgorithmName.SHA256, 64);
    }
    static async Task<byte[]> Mac(string path, byte[] key, long length, CancellationToken ct)
    {
        using var h = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, key);
        await using var file = File.OpenRead(path);
        var buffer = new byte[81920];
        while (length > 0)
        {
            int read = await file.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, length)), ct);
            if (read == 0) throw new InvalidDataException("Yedek eksik.");
            h.AppendData(buffer, 0, read); length -= read;
        }
        return h.GetHashAndReset();
    }
    public static async Task Encrypt(string clearPath, string encryptedPath, string password, CancellationToken ct)
    {
        bool created = false;
        byte[] salt = RandomNumberGenerator.GetBytes(32), iv = RandomNumberGenerator.GetBytes(16), key = Key(password, salt);
        try
        {
            using var aes = Aes.Create(); aes.Key = key[..32]; aes.IV = iv;
            await using (var output = new FileStream(encryptedPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                await output.WriteAsync(Magic, ct); await output.WriteAsync(salt, ct); await output.WriteAsync(iv, ct);
                await using var crypto = new CryptoStream(output, aes.CreateEncryptor(), CryptoStreamMode.Write, leaveOpen: true);
                await using var input = File.OpenRead(clearPath);
                await input.CopyToAsync(crypto, ct); await crypto.FlushFinalBlockAsync(ct);
            }
            byte[] mac = await Mac(encryptedPath, key[32..], new FileInfo(encryptedPath).Length, ct);
            await using var append = new FileStream(encryptedPath, FileMode.Append, FileAccess.Write, FileShare.None);
            await append.WriteAsync(mac, ct);
            append.Flush(flushToDisk: true);
        }
        catch { if (created && File.Exists(encryptedPath)) File.Delete(encryptedPath); throw; }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    public static async Task Decrypt(string encryptedPath, string clearPath, string password, CancellationToken ct)
    {
        bool created = false;
        // Keep the source open without write sharing throughout authentication and decryption.
        await using var input = new FileStream(encryptedPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (input.Length < HeaderSize + MacSize + 16 || input.Length > 100L * 1024 * 1024 * 1024) throw new InvalidDataException("Yedek boyutu geçersiz.");
        byte[] header = new byte[HeaderSize]; await input.ReadExactlyAsync(header, ct);
        if (!header[..8].SequenceEqual(Magic)) throw new InvalidDataException("Yedek biçimi geçersiz.");
        byte[] key = Key(password, header[8..40]);
        try
        {
            var expected = await Mac(encryptedPath, key[32..], input.Length - MacSize, ct);
            input.Position = input.Length - MacSize; byte[] actual = new byte[MacSize]; await input.ReadExactlyAsync(actual, ct);
            if (!CryptographicOperations.FixedTimeEquals(expected, actual)) throw new InvalidDataException("Yedek parolası yanlış veya dosya değiştirilmiş.");
            using var aes = Aes.Create(); aes.Key = key[..32]; aes.IV = header[40..56];
            input.Position = HeaderSize;
            await using var output = new FileStream(clearPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            created = true;
            await using var crypto = new CryptoStream(output, aes.CreateDecryptor(), CryptoStreamMode.Write, leaveOpen: true);
            long remaining = input.Length - HeaderSize - MacSize; byte[] buffer = new byte[81920];
            while (remaining > 0)
            {
                int n = await input.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, remaining)), ct);
                if (n == 0) throw new InvalidDataException("Yedek eksik.");
                await crypto.WriteAsync(buffer.AsMemory(0, n), ct); remaining -= n;
            }
            await crypto.FlushFinalBlockAsync(ct);
        }
        catch { if (created && File.Exists(clearPath)) File.Delete(clearPath); throw; }
        finally { CryptographicOperations.ZeroMemory(key); }
    }
    static string[] LocalFiles(string folder)
    {
        var files = new List<string>();
        foreach (var name in new[] { "config.dpapi", "panel.pfx", "graph.pfx", "response.pfx" })
            if (File.Exists(Path.Combine(folder, name))) files.Add(name);
        string keys = Path.Combine(folder, "keys");
        if (Directory.Exists(keys))
        {
            if (File.GetAttributes(keys).HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException("Bağlantılı anahtar dizini reddedildi.");
            files.AddRange(Directory.GetFiles(keys, "*.xml", SearchOption.TopDirectoryOnly).Select(p => "keys/" + Path.GetFileName(p)));
        }
        foreach (var name in files)
            if (File.GetAttributes(Path.Combine(folder, name)).HasFlag(FileAttributes.ReparsePoint)) throw new InvalidDataException("Bağlantılı yedek dosyası reddedildi.");
        return files.ToArray();
    }
    public static async Task Backup(string database, Guid tenant, string folder, string encryptedPath, string password, string work, CancellationToken ct)
    {
        string clear = Path.Combine(work, "backup.zip");
        string partial = encryptedPath + ".partial-" + Guid.NewGuid().ToString("N");
        bool clearCreated = false, partialCreated = false;
        try
        {
            await using (var c = new NpgsqlConnection(database))
            {
                await c.OpenAsync(ct); await using var t = await c.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
                await using (var q = new NpgsqlCommand("SELECT max(version) FROM schema_versions", c, t))
                    if (Convert.ToInt32(await q.ExecuteScalarAsync(ct)) != 5) throw new InvalidDataException("Yedekleme için kurulu şema 5 olmalı.");
                using var archive = new FileStream(clear, FileMode.CreateNew);
                clearCreated = true;
                using var zip = new ZipArchive(archive, ZipArchiveMode.Create);
                await using (var manifest = zip.CreateEntry("manifest.json").Open())
                    await JsonSerializer.SerializeAsync(manifest, new Manifest(2, 5, tenant, Environment.MachineName, DateTimeOffset.UtcNow, Tables, c.PostgreSqlVersion.Major), cancellationToken: ct);
                foreach (var table in Tables)
                {
                    await using var data = zip.CreateEntry("db/" + table + ".bin", CompressionLevel.Fastest).Open();
                    await using var copy = await c.BeginRawBinaryCopyAsync($"COPY public.{table} TO STDOUT (FORMAT BINARY)", ct);
                    await copy.CopyToAsync(data, ct);
                }
                foreach (var name in LocalFiles(folder)) zip.CreateEntryFromFile(Path.Combine(folder, name), "local/" + name);
                await t.CommitAsync(ct);
            }
            await Encrypt(clear, partial, password, ct);
            partialCreated = true;
            // Verify authentication immediately; an encrypted file is only declared complete after a round trip.
            string verify = Path.Combine(work, "verify.zip");
            bool verifyCreated = false;
            try { await Decrypt(partial, verify, password, ct); verifyCreated = true; } finally { if (verifyCreated && File.Exists(verify)) File.Delete(verify); }
            ct.ThrowIfCancellationRequested();
            File.Move(partial, encryptedPath, overwrite: false);
        }
        finally { if (clearCreated && File.Exists(clear)) File.Delete(clear); if (partialCreated && File.Exists(partial)) File.Delete(partial); }
    }
    public static async Task Restore(string adminDatabase, string target, string owner, Guid tenant, string encryptedPath, string password, string work, CancellationToken ct)
    {
        if (!SafeName().IsMatch(target) || target.StartsWith("pg_", StringComparison.Ordinal) || !SafeName().IsMatch(owner)) throw new ArgumentException("Hedef/rol adını küçük harf, rakam ve alt çizgiyle girin; mevcut veritabanı kullanılmaz.");
        string clear = Path.Combine(work, "restore.zip");
        bool clearCreated = false;
        try
        {
            await Decrypt(encryptedPath, clear, password, ct);
            clearCreated = true;
            using var zip = ZipFile.OpenRead(clear);
            if (zip.Entries.Count > 1000 || zip.Entries.Sum(e => e.Length) > 100L * 1024 * 1024 * 1024) throw new InvalidDataException("Yedek sınırı aşıldı.");
            var mentry = zip.GetEntry("manifest.json") ?? throw new InvalidDataException("Yedek bildirimi eksik.");
            if (mentry.Length > 16384) throw new InvalidDataException("Yedek bildirimi büyük.");
            await using var ms = mentry.Open(); var manifest = await JsonSerializer.DeserializeAsync<Manifest>(ms, cancellationToken: ct);
            if (manifest == null || manifest.Format is not (1 or 2) || manifest.Schema != 5 || manifest.Tenant != tenant || manifest.Tables == null || !manifest.Tables.SequenceEqual(Tables)) throw new InvalidDataException("Yedek sürümü, tabloları veya şirket kimliği uyuşmuyor.");
            if (zip.Entries.Select(e => e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != zip.Entries.Count) throw new InvalidDataException("Tekrarlı yedek girdisi.");
            var allowed = Tables.Select(t => "db/" + t + ".bin").Append("manifest.json").Concat(new[] { "config.dpapi", "panel.pfx", "graph.pfx", "response.pfx" }.Select(f => "local/" + f)).ToHashSet(StringComparer.Ordinal);
            foreach (var entry in zip.Entries)
                if (!allowed.Contains(entry.FullName) && !Regex.IsMatch(entry.FullName, "^local/keys/[a-zA-Z0-9_-]+[.]xml$", RegexOptions.CultureInvariant)) throw new InvalidDataException("Yedekte beklenmeyen yol.");
            if (Tables.Any(t => zip.GetEntry("db/" + t + ".bin") == null)) throw new InvalidDataException("Yedek tablosu eksik.");
            var cs = new NpgsqlConnectionStringBuilder(adminDatabase);
            if (string.Equals(cs.Database, target, StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Mevcut veritabanı hedef olamaz.");
            await using (var admin = new NpgsqlConnection(cs.ConnectionString))
            {
                await admin.OpenAsync(ct);
                ValidatePostgresCompatibility(manifest, admin.PostgreSqlVersion.Major);
                // CREATE (never DROP/overwrite). PostgreSQL itself rejects an existing target, including concurrent creation.
                await using var create = new NpgsqlCommand($"CREATE DATABASE \"{target}\" OWNER \"{owner}\" TEMPLATE template0", admin);
                await create.ExecuteNonQueryAsync(ct);
            }
            cs.Database = target;
            await using var c = new NpgsqlConnection(cs.ConnectionString); await c.OpenAsync(ct);
            await using var tx = await c.BeginTransactionAsync(ct);
            await using (var role = new NpgsqlCommand($"SET LOCAL ROLE \"{owner}\"", c, tx)) await role.ExecuteNonQueryAsync(ct);
            await Migrate(c, tx, ct);
            foreach (var table in Tables)
            {
                await using var entry = zip.GetEntry("db/" + table + ".bin")!.Open();
                await using var copy = await c.BeginRawBinaryCopyAsync($"COPY public.{table} FROM STDIN (FORMAT BINARY)", ct);
                await entry.CopyToAsync(copy, ct);
            }
            const string freeze = """
                UPDATE configuration SET version=version+1,payload=jsonb_set(jsonb_set(payload,'{emergencyStop}','true'),'{rules}',
                    (SELECT coalesce(jsonb_agg(jsonb_set(r,'{mode}','"Observe"')), '[]'::jsonb) FROM jsonb_array_elements(payload->'rules') r)) || jsonb_build_object('version',version+1);
                UPDATE outbox SET status='Cancelled',updated_at=now() WHERE status IN ('Pending','Paused');
                UPDATE actions SET status='Unknown',reason='Restored offline: verify original operation before any retry' WHERE status='Pending';
                INSERT INTO audit VALUES(gen_random_uuid(),now(),'recovery','recovery.restore','offline-database','Emergency stop enabled; rules Observe; old mail Cancelled; pending actions Unknown. Re-authorize before activation.');
                """;
            await using (var freezeCmd = new NpgsqlCommand(freeze, c, tx)) await freezeCmd.ExecuteNonQueryAsync(ct);
            await tx.CommitAsync(ct);
            string local = Path.Combine(work, "local"); Directory.CreateDirectory(local);
            foreach (var entry in zip.Entries.Where(e => e.FullName.StartsWith("local/", StringComparison.Ordinal)))
            {
                string dest = Path.Combine(work, entry.FullName.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!); entry.ExtractToFile(dest, overwrite: false);
            }
            await File.WriteAllTextAsync(Path.Combine(work, "recovery-info.json"), JsonSerializer.Serialize(manifest), ct);
        }
        finally { if (clearCreated && File.Exists(clear)) File.Delete(clear); }
    }
}
