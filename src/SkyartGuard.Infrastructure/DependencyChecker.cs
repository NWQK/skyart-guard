using System.Net.Http.Json;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using SkyartGuard.Core;
namespace SkyartGuard.Infrastructure;

public sealed class DependencyChecker(HttpClient http, IReadOnlyList<DependencyComponent> catalog) : IDependencyChecker
{
    const int MaxResponseBytes = 2 * 1024 * 1024;
    public static IReadOnlyList<DependencyComponent> InstalledCatalog()
    {
        using var s = typeof(PgStore).Assembly.GetManifestResourceStream("SkyartGuard.Infrastructure.dependency-catalog.json") ?? throw new InvalidOperationException("Dependency catalog missing.");
        var list = JsonSerializer.Deserialize<List<DependencyComponent>>(s, JsonDefaults.Options) ?? [];
        string rid = RuntimeInformation.RuntimeIdentifier;
        list.Add(new("NuGet", "Microsoft.NETCore.App.Runtime." + rid, Environment.Version.ToString(), true));
        var aspnet = typeof(Microsoft.AspNetCore.Builder.WebApplication).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0];
        if (aspnet != null) list.Add(new("NuGet", "Microsoft.AspNetCore.App.Runtime." + rid, aspnet, true));
        return list.DistinctBy(x => (x.Ecosystem, x.Name, x.Version)).ToArray();
    }
    public static bool IsNewer(string latest, string current)
    {
        if (!Version.TryParse(latest.Split('-','+')[0], out var a) || !Version.TryParse(current.Split('-','+')[0], out var b)) return false;
        return a > b || a == b && current.Contains('-') && !latest.Contains('-');
    }
    async Task<JsonDocument> GetJson(HttpRequestMessage request, CancellationToken ct)
    {
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > MaxResponseBytes) throw new InvalidDataException("Metadata response too large.");
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var data = new MemoryStream(); var buffer = new byte[16384]; int read;
        while ((read = await stream.ReadAsync(buffer, ct)) > 0)
        {
            if (data.Length + read > MaxResponseBytes) throw new InvalidDataException("Metadata response too large.");
            data.Write(buffer, 0, read);
        }
        return JsonDocument.Parse(data.ToArray());
    }
    public async Task<DependencyReport> Check(CancellationToken ct)
    {
        if (catalog.Count is < 1 or > 2000) throw new InvalidOperationException("Dependency catalog size invalid.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromMinutes(2));
        using var gate = new SemaphoreSlim(8);
        var errors = new List<string>();
        var tasks = catalog.Select(async p =>
        {
            await gate.WaitAsync(ct);
            try
            {
                if (!Regex.IsMatch(p.Name, p.Ecosystem == "NuGet" ? @"^[A-Za-z0-9_.-]+$" : @"^(@[A-Za-z0-9_.-]+/)?[A-Za-z0-9_.-]+$")) throw new InvalidDataException("Invalid package name.");
                string url = p.Ecosystem switch
                {
                    "NuGet" => "https://api.nuget.org/v3-flatcontainer/" + p.Name.ToLowerInvariant() + "/index.json",
                    "npm" => "https://registry.npmjs.org/" + Uri.EscapeDataString(p.Name) + "/latest",
                    _ => throw new InvalidDataException("Unknown ecosystem.")
                };
                using var req = new HttpRequestMessage(HttpMethod.Get, url); using var doc = await GetJson(req, timeout.Token);
                string? latest = p.Ecosystem == "npm" ? doc.RootElement.GetProperty("version").GetString() : doc.RootElement.GetProperty("versions").EnumerateArray().Select(x => x.GetString()!).Where(x => !x.Contains('-')).OrderBy(x => Version.TryParse(x, out var v) ? v : new Version(0,0)).LastOrDefault();
                if (latest == null || !Version.TryParse(latest.Split('-','+')[0], out _)) throw new InvalidDataException("Invalid latest version metadata.");
                return new DependencyStatus(p, latest, latest != null && IsNewer(latest, p.Version), null);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) when (ex is not OutOfMemoryException) { return new DependencyStatus(p, null, false, ex.GetType().Name); }
            finally { gate.Release(); }
        });
        var packages = await Task.WhenAll(tasks);
        bool scanComplete = false; var findings = new List<DependencyFinding>();
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.osv.dev/v1/querybatch") { Content = JsonContent.Create(new { queries = catalog.Select(p => new { package = new { name = p.Name, ecosystem = p.Ecosystem }, version = p.Version }) }) };
            using var doc = await GetJson(request, timeout.Token);
            var results = doc.RootElement.GetProperty("results").EnumerateArray().ToArray();
            if (results.Length != catalog.Count) throw new InvalidDataException("Incomplete security response.");
            if(results.Any(r=>r.TryGetProperty("error",out _) || r.TryGetProperty("code",out _) || r.TryGetProperty("next_page_token",out _))) throw new InvalidDataException("Incomplete per-package security response.");
            for (int n = 0; n < results.Length; n++)
            if (results[n].TryGetProperty("vulns", out var vulns))
            foreach (var vuln in vulns.EnumerateArray())
            {
                string id = vuln.GetProperty("id").GetString() ?? "";
                if (!Regex.IsMatch(id, @"^[A-Za-z0-9_.-]{1,100}$")) throw new InvalidDataException("Invalid advisory identifier.");
                var p = catalog[n];
                findings.Add(new(id, p.Name, p.Version, p.Ecosystem, "Unknown", "Etkilenen paket sürümü; duyurunun önem derecesini ve kullanım koşullarını inceleyin.", "https://osv.dev/vulnerability/" + Uri.EscapeDataString(id)));
            }
            scanComplete = true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is not OutOfMemoryException) { errors.Add("Security scan: " + ex.GetType().Name); }
        if (packages.Any(x => x.Error != null)) errors.Add("Bazı sürüm kaynakları sorgulanamadı; boş sonuç güncel/güvenli anlamına gelmez.");
        return new(DateTimeOffset.UtcNow, scanComplete, packages, findings.DistinctBy(x => (x.AdvisoryId, x.Package, x.Version)).ToArray(), errors.ToArray());
    }
}
