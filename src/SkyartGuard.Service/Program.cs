using System.Net;
using System.Threading.RateLimiting;
using System.Security.Claims;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Npgsql;
using SkyartGuard.Core;
using SkyartGuard.Infrastructure;
using SkyartGuard.Service;

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseWindowsService(o => o.ServiceName = "SkyartGuard");
var securePath = Environment.GetEnvironmentVariable("SKYART_CONFIG") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "SkyartGuard", "config.dpapi");
if (File.Exists(securePath))
{
    if (!OperatingSystem.IsWindows())
        throw new InvalidOperationException("DPAPI configuration requires Windows.");
    byte[] clear = ProtectedData.Unprotect(Convert.FromBase64String(File.ReadAllText(securePath)), Encoding.UTF8.GetBytes("SkyartGuard-v1"), DataProtectionScope.LocalMachine);
    builder.Configuration.AddJsonStream(new MemoryStream(clear));
}
var connection = builder.Configuration.GetSection("Guard").Get<GuardConnectionOptions>() ?? new();
if (connection.TenantId == Guid.Empty) throw new InvalidOperationException("Guard:TenantId required.");
if (connection.Demo && !builder.Environment.IsDevelopment()) throw new InvalidOperationException("Demo is Development-only.");
if (string.IsNullOrWhiteSpace(connection.Database)) throw new InvalidOperationException("Guard:Database required.");
if (args.Contains("--backup") || args.Contains("--restore"))
{
    if (!OperatingSystem.IsWindows() || !new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
        throw new InvalidOperationException("Recovery requires a local Windows administrator.");
    string Arg(string name) { int index = Array.IndexOf(args, name); return index >= 0 && index + 1 < args.Length ? args[index + 1] : throw new ArgumentException("Missing recovery argument."); }
    string password = Environment.GetEnvironmentVariable("SKYART_BACKUP_PASSWORD") ?? "";
    Environment.SetEnvironmentVariable("SKYART_BACKUP_PASSWORD", null);
    string adminDatabase = Environment.GetEnvironmentVariable("SKYART_RECOVERY_DATABASE") ?? "";
    Environment.SetEnvironmentVariable("SKYART_RECOVERY_DATABASE", null);
    string work = Arg("--work");
    if (args.Contains("--backup")) await Recovery.Backup(connection.Database, connection.TenantId, Path.GetDirectoryName(securePath)!, Arg("--file"), password, work, CancellationToken.None);
    else {
        if (Arg("--owner") == new NpgsqlConnectionStringBuilder(connection.Database).Username) throw new ArgumentException("Runtime rolü şema sahibi olarak kullanılamaz.");
        await Recovery.Restore(adminDatabase, Arg("--target"), Arg("--owner"), connection.TenantId, Arg("--file"), password, work, CancellationToken.None);
    }
    Console.WriteLine("Recovery operation completed."); return;
}
if (args.Contains("--migrate"))
{
    await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("SKYART_MIGRATION_DATABASE") ?? connection.Database);
    await using var c = await db.OpenConnectionAsync();
    await using var tx = await c.BeginTransactionAsync();
    await using (var l = new NpgsqlCommand("SELECT pg_advisory_xact_lock(8192319)", c, tx))
        await l.ExecuteNonQueryAsync();
    foreach (var name in new[] { "001_initial.sql", "002_operations.sql", "003_delivery_performance.sql", "004_dependency_health.sql", "005_panel_security.sql" })
    {
        using var stream = typeof(PgStore).Assembly.GetManifestResourceStream("SkyartGuard.Infrastructure." + name) ?? throw new InvalidOperationException("Migration resource missing.");
        using var reader = new StreamReader(stream);
        await using var cmd = new NpgsqlCommand(await reader.ReadToEndAsync(), c, tx);
        await cmd.ExecuteNonQueryAsync();
    }
    await tx.CommitAsync();
    Console.WriteLine("Schema version 5 ready.");
    return;
}
if (!connection.Demo)
{
    await using var runtime = new NpgsqlConnection(connection.Database); await runtime.OpenAsync();
    await using var privileges = new NpgsqlCommand("""
        SELECT rolsuper OR rolcreaterole OR rolcreatedb OR rolreplication OR rolbypassrls
        OR EXISTS(SELECT 1 FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
                  WHERE n.nspname='public' AND c.relkind='r' AND pg_has_role(current_user,c.relowner,'MEMBER'))
        FROM pg_roles WHERE rolname=current_user
        """, runtime);
    if (await privileges.ExecuteScalarAsync() is not false) throw new InvalidOperationException("Runtime database role must not be privileged or a member of the schema-owner role. Use the dedicated application account.");
}
string authority = $"https://login.microsoftonline.com/{connection.TenantId}/v2.0";
string webClient = builder.Configuration["Entra:ClientId"] ?? "";
if (!connection.Demo && string.IsNullOrWhiteSpace(webClient)) throw new InvalidOperationException("Entra web application configuration required.");
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddSingleton(connection);
builder.Services.AddSingleton<PanelAccessRecorder>();
builder.Services.AddSingleton(NpgsqlDataSource.Create(connection.Database));
builder.Services.AddSingleton<IStore, PgStore>();
builder.Services.AddSingleton<GraphClient>();
builder.Services.AddSingleton<ILogSource>(sp => connection.Demo ? new DemoLogSource(connection) : new GraphLogSource(sp.GetRequiredService<GraphClient>(), connection));
builder.Services.AddSingleton<IResponder, GraphResponder>();
builder.Services.AddSingleton<INotificationSender, NotificationSender>();
builder.Services.AddSingleton<DetectionEngine>();
builder.Services.AddSingleton<HealthState>();
builder.Services.AddSingleton<ConnectionDiagnostics>();
builder.Services.AddSingleton<IDependencyChecker>(_ => new DependencyChecker(new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(20) }, DependencyChecker.InstalledCatalog()));
builder.Services.AddSingleton<DependencyWorker>();
builder.Services.AddHostedService(sp=>sp.GetRequiredService<DependencyWorker>());
builder.Services.AddSingleton<ResponseService>();
builder.Services.AddSingleton<MonitoringWorker>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<MonitoringWorker>());
builder.Services.AddHostedService<DeliveryWorker>();
builder.Services.AddHostedService<HealthReporter>();
var protection = builder.Services.AddDataProtection().SetApplicationName("SkyartGuard");
string keyPath = builder.Configuration["DataProtection:Path"] ?? Path.Combine(builder.Environment.ContentRootPath, "data-protection");
protection.PersistKeysToFileSystem(new DirectoryInfo(keyPath));
if (OperatingSystem.IsWindows()) protection.ProtectKeysWithDpapi(protectToLocalMachine: true);
builder.Services.AddAuthentication(o => { o.DefaultScheme = "Cookies"; o.DefaultChallengeScheme = connection.Demo ? "Cookies" : "Entra"; })
 .AddCookie("Cookies", o => { o.Cookie.Name = "__Host-SkyartGuard"; o.Cookie.HttpOnly = true; o.Cookie.SecurePolicy = CookieSecurePolicy.Always; o.Cookie.SameSite = SameSiteMode.Lax; o.ExpireTimeSpan = TimeSpan.FromHours(1); o.SlidingExpiration = false; o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; }; o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; }; })
 .AddOpenIdConnect("Entra", o => { o.Authority = authority; o.ClientId = connection.Demo ? "demo-disabled" : webClient; o.ClientSecret = builder.Configuration["Entra:ClientSecret"]; o.ResponseType = OpenIdConnectResponseType.Code; o.UsePkce = true; o.SaveTokens = false; o.MapInboundClaims = false; o.TokenValidationParameters.NameClaimType = "name"; o.TokenValidationParameters.RoleClaimType = "roles"; o.CallbackPath = "/signin-oidc"; o.Scope.Clear(); o.Scope.Add("openid"); o.Scope.Add("profile"); o.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always; o.NonceCookie.SecurePolicy = CookieSecurePolicy.Always;
    o.Events.OnTicketReceived = async c => {
        if (c.Principal == null || !PanelPolicy.Roles.Any(c.Principal.IsInRole) || !Guid.TryParse(c.Principal.FindFirstValue("oid"), out _)) {
            await c.HttpContext.RequestServices.GetRequiredService<PanelAccessRecorder>().Record(c.HttpContext, c.Principal, "denied", 403, c.HttpContext.RequestAborted);
            c.HandleResponse(); c.Response.StatusCode = 403; await c.Response.WriteAsync("Bu uygulama için atanmış bir rolünüz yok."); return;
        }
        ((ClaimsIdentity)c.Principal.Identity!).AddClaim(new("skyart_session", Guid.NewGuid().ToString("N")));
        // Fail closed: login, its audit and the notification reservation must persist before issuing a session.
        await c.HttpContext.RequestServices.GetRequiredService<PanelAccessRecorder>().Record(c.HttpContext, c.Principal, "login", 200, c.HttpContext.RequestAborted);
    };
    o.Events.OnRemoteFailure = async c => {
        await c.HttpContext.RequestServices.GetRequiredService<PanelAccessRecorder>().BestEffort(c.HttpContext, "denied", 403);
        c.HandleResponse(); c.Response.StatusCode = 403; await c.Response.WriteAsync("Oturum doğrulanamadı. Yetkinizi IT ile kontrol edin.");
    };
 });
builder.Services.AddAuthorization(o => { o.AddPolicy("Read", p => p.RequireAuthenticatedUser().RequireRole("Skyart.Admin", "Skyart.Analyst", "Skyart.Viewer", "Skyart.ScopedViewer")); o.AddPolicy("Analyze", p => p.RequireRole("Skyart.Admin", "Skyart.Analyst")); o.AddPolicy("Admin", p => p.RequireRole("Skyart.Admin")); });
builder.Services.AddAntiforgery(o => { o.HeaderName = "X-CSRF-TOKEN"; o.Cookie.Name = "__Host-SkyartCsrf"; o.Cookie.SecurePolicy = CookieSecurePolicy.Always; o.Cookie.HttpOnly = true; });
builder.Services.AddRateLimiter(o => {
    o.RejectionStatusCode = 429;
    o.AddPolicy("api", c => RateLimitPartition.GetFixedWindowLimiter(c.User.FindFirstValue("oid") ?? c.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new() { PermitLimit = 120, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy("health", c => RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new() { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    o.AddPolicy("login", c => RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new() { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});
builder.WebHost.ConfigureKestrel(o => { o.AddServerHeader = false; o.Limits.MaxRequestBodySize = 128 * 1024; o.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(15); });
var app = builder.Build();
await app.Services.GetRequiredService<IStore>().Initialize(CancellationToken.None);
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Content-Security-Policy"] = "default-src 'self'; script-src 'self'; style-src 'self'; style-src-attr 'unsafe-inline'; img-src 'self' data:; connect-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'self'; form-action 'self' https://login.microsoftonline.com";
    ctx.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    if (ctx.Request.Path.StartsWithSegments("/api") || ctx.Request.Path.StartsWithSegments("/auth"))
        ctx.Response.Headers.CacheControl = "no-store";
    try
    {
        await next();
    }
    catch (AntiforgeryValidationException) { ctx.Response.StatusCode = 400; await ctx.Response.WriteAsJsonAsync(new { error = "Güvenlik doğrulaması başarısız; sayfayı yenileyin." }); }
    catch (ArgumentException ex) { ctx.Response.StatusCode = 400; await ctx.Response.WriteAsJsonAsync(new { error = ex.Message }); }
    catch (KeyNotFoundException) { ctx.Response.StatusCode = 404; }
    catch (OperationCanceledException) when (ctx.RequestAborted.IsCancellationRequested) { }
    catch (Exception ex) { app.Logger.LogError("Request failed ({Type}), trace {Trace}", ex.GetType().Name, ctx.TraceIdentifier); if (!ctx.Response.HasStarted) { ctx.Response.StatusCode = 503; await ctx.Response.WriteAsJsonAsync(new { error = "İşlem tamamlanamadı.", traceId = ctx.TraceIdentifier }); } }
});
if (!app.Environment.IsDevelopment()) { app.UseHsts(); app.UseHttpsRedirection(); }
app.UseAuthentication();
app.Use(async (ctx, next) => {
    int? failedStatus = null;
    try { await next(); }
    catch (Exception ex) { failedStatus = ex is AntiforgeryValidationException or ArgumentException ? 400 : 503; throw; }
    finally {
        if (ctx.Request.Path.StartsWithSegments("/api"))
            await ctx.RequestServices.GetRequiredService<PanelAccessRecorder>().BestEffort(ctx, (failedStatus ?? ctx.Response.StatusCode) is 401 or 403 or 429 ? "denied" : "request", failedStatus ?? ctx.Response.StatusCode);
    }
});
app.UseRateLimiter();
app.UseAuthorization();
app.MapGet("/health/live", () => Results.Ok(new { status = "alive" })).RequireRateLimiting("health");
app.MapGet("/health/ready", async (IStore store, HealthState health) => { try { var settings = await store.Settings(CancellationToken.None); return health.LastCollection != null && DateTimeOffset.UtcNow - health.LastCollection < TimeSpan.FromMinutes(settings.StaleAfterMinutes) ? Results.Ok(new { status = "ready" }) : Results.StatusCode(503); } catch { return Results.StatusCode(503); } }).RequireRateLimiting("health");
app.MapGet("/auth/info", (HttpContext c) => Results.Ok(new { authenticated = c.User.Identity?.IsAuthenticated ?? false, name = c.User.Identity?.Name, roles = c.User.FindAll("roles").Select(x => x.Value), demo = connection.Demo, scope = Scope(c) })).RequireRateLimiting("api");
app.MapGet("/auth/login", async (HttpContext c) => {
    if (connection.Demo) return Results.NotFound();
    await c.RequestServices.GetRequiredService<PanelAccessRecorder>().Record(c, null, "challenge", 302, c.RequestAborted);
    return Results.Challenge(new AuthenticationProperties { RedirectUri = "/" }, ["Entra"]);
}).RequireRateLimiting("login");
app.MapGet("/auth/csrf", (HttpContext c, IAntiforgery anti) => Results.Ok(new { token = anti.GetAndStoreTokens(c).RequestToken })).RequireRateLimiting("api");
app.MapPost("/auth/demo", async (HttpContext c, IAntiforgery anti, IStore store) => { await anti.ValidateRequestAsync(c); if (!connection.Demo || !IPAddress.IsLoopback(c.Connection.RemoteIpAddress ?? IPAddress.None)) return Results.NotFound(); var identity = new ClaimsIdentity([new("name", "Skyart Demo"), new("oid", "demo-admin"), new("roles", "Skyart.Admin"), new("skyart_session", Guid.NewGuid().ToString("N"))], "Cookies", "name", "roles"); await c.RequestServices.GetRequiredService<PanelAccessRecorder>().Record(c, new ClaimsPrincipal(identity), "login", 200, c.RequestAborted); await c.SignInAsync("Cookies", new ClaimsPrincipal(identity)); return Results.Ok(); }).RequireRateLimiting("login");
app.MapPost("/auth/logout", async (HttpContext c, IAntiforgery anti) => { await anti.ValidateRequestAsync(c); await c.RequestServices.GetRequiredService<PanelAccessRecorder>().BestEffort(c, "logout", 200); await c.SignOutAsync("Cookies"); return Results.Ok(); }).RequireAuthorization("Read").RequireRateLimiting("api");
var api = app.MapGroup("/api").RequireAuthorization("Read").RequireRateLimiting("api");
api.AddEndpointFilter(async (context, next) => { if (!HttpMethods.IsGet(context.HttpContext.Request.Method) && !HttpMethods.IsHead(context.HttpContext.Request.Method) && !HttpMethods.IsOptions(context.HttpContext.Request.Method)) await context.HttpContext.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context.HttpContext); return await next(context); });
string Actor(HttpContext c) => c.User.FindFirstValue("oid") ?? "unknown";
string[]? Scope(HttpContext c)
{
    if (c.User.IsInRole("Skyart.Admin") || c.User.IsInRole("Skyart.Analyst") || c.User.IsInRole("Skyart.Viewer"))
        return null;
    return builder.Configuration.GetSection($"ViewerScopes:{Actor(c)}").Get<string[]>() ?? [];
}
bool CanSee(HttpContext c, Incident i) { var scope = Scope(c); return scope == null || (i.UserIds.Length > 0 && i.UserIds.All(u => scope.Contains(u, StringComparer.OrdinalIgnoreCase))); }
api.MapGet("/dashboard", async (HttpContext c, IStore store, HealthState health, INotificationSender sender) => { var ct = c.RequestAborted; var page = await store.Incidents(1, 100, null, ct); var items = page.Items.Where(i => CanSee(c, i)).ToArray(); var logs = await store.Logs(1, 100, null, ct); var scope = Scope(c); return Results.Ok(new { health = health.Snapshot(connection, sender), settingsVersion = (await store.Settings(ct)).Version, incidents = items, open = items.Count(i => i.Status is IncidentStatus.Open or IncidentStatus.Investigating), critical = items.Count(i => i.Severity == Severity.Critical), recentLogs = logs.Items.Where(x => scope == null || scope.Contains(x.UserId ?? "")), notificationStats = scope == null ? await store.DeliveryStats(ct) : null }); });
api.MapGet("/incidents", async (HttpContext c, IStore store, int page = 1, int size = 25, IncidentStatus? status = null) => { var result = await store.Incidents(Math.Clamp(page, 1, 10000), Math.Clamp(size, 1, 100), status, c.RequestAborted); var scope = Scope(c); return Results.Ok(scope == null ? result : new Page<Incident>(result.Items.Where(i => CanSee(c, i)).ToArray(), -1, result.Number, result.Size)); });
api.MapGet("/incidents/{id:guid}", async (Guid id, HttpContext c, IStore store) => { var item = await store.Incident(id, c.RequestAborted); return item != null && CanSee(c, item) ? Results.Ok(item) : Results.NotFound(); });
api.MapPut("/incidents/{id:guid}", async (Guid id, StatusChange input, HttpContext c, IStore store) => { if (input.Note == null || input.Note.Length > 2000 || !Enum.IsDefined(input.Status)) throw new ArgumentException("Geçersiz durum/not."); await store.UpdateIncident(id, input.Status, input.Note, Actor(c), c.RequestAborted); return Results.Ok(); }).RequireAuthorization("Analyze");
api.MapGet("/logs", async (HttpContext c, IStore store, int page = 1, int size = 25, string? user = null) => { if (user?.Length > 320) throw new ArgumentException("Arama çok uzun."); var scope = Scope(c); if (scope != null && (user == null || !scope.Contains(user, StringComparer.OrdinalIgnoreCase))) return Results.Forbid(); return Results.Ok(await store.Logs(Math.Clamp(page, 1, 10000), Math.Clamp(size, 1, 100), user, c.RequestAborted)); });
api.MapGet("/settings", async (HttpContext c, IStore store) => Results.Ok(await store.Settings(c.RequestAborted))).RequireAuthorization("Admin");
api.MapPut("/settings", async (MonitorSettings input, HttpContext c, IStore store) => { if (!await store.SaveSettings(input, Actor(c), c.RequestAborted)) return Results.Conflict(new { error = "Ayarlar başka bir oturumda değişti. Yenileyin." }); return Results.Ok(await store.Settings(c.RequestAborted)); }).RequireAuthorization("Admin");
api.MapGet("/deliveries", async (HttpContext c, IStore store, int page=1, int size=25, string? status=null, string? recipient=null, bool? backup=null) => Results.Ok(await store.DeliveryHistory(Math.Clamp(page,1,10000), Math.Clamp(size,1,100), status, recipient, backup, c.RequestAborted))).RequireAuthorization("Admin");
api.MapGet("/audit", async (HttpContext c, IStore store) => Results.Ok(await store.AuditLog(c.RequestAborted))).RequireAuthorization("Admin");
api.MapGet("/actions", async (HttpContext c, IStore store) => Results.Ok(await store.Actions(c.RequestAborted))).RequireAuthorization("Admin");
api.MapPost("/incidents/{id:guid}/respond", async (Guid id, ResponseInput input, HttpContext c, ResponseService service) => Results.Ok(await service.Execute(id, input.UserId, Actor(c), false, c.RequestAborted))).RequireAuthorization("Admin");
api.MapPost("/collect", (MonitoringWorker worker) => { worker.Wake(); return Results.Accepted(); }).RequireAuthorization("Admin");
api.MapGet("/system", (HealthState health, INotificationSender sender) => Results.Ok(new { health = health.Snapshot(connection, sender), connection.Demo, connection.DirectoryAuditEnabled, connection.InboxRulesEnabled, responseConfigured = !string.IsNullOrEmpty(connection.ResponseClientId), mailConfigured = !string.IsNullOrEmpty(connection.SenderMailbox), tenant = connection.TenantId })).RequireAuthorization("Admin");
api.MapPut("/incidents/{id:guid}/assignment", async (Guid id, Assignment input, HttpContext c, IStore store) => { await store.AssignIncident(id, input, Actor(c), c.RequestAborted); return Results.Ok(); }).RequireAuthorization("Analyze");
api.MapGet("/licenses/renewals", async (HttpContext c, IStore store) => Results.Ok(await store.Renewals(c.RequestAborted))).RequireAuthorization("Admin");
api.MapPost("/licenses/{id:guid}/renew", async (Guid id, RenewalInput input, HttpContext c, IStore store) => { await store.MarkRenewed(id, input.Period, Actor(c), c.RequestAborted); return Results.Ok(); }).RequireAuthorization("Admin");
api.MapPost("/connections/test", async (HttpContext c, ConnectionDiagnostics tests, IStore store) => { var result = await tests.Check(c.RequestAborted); await store.Audit(Actor(c), "connection.test", "system", string.Join("; ", result.Select(x => x.Name + "=" + x.Status)), c.RequestAborted); return Results.Ok(result); }).RequireAuthorization("Admin");
api.MapPost("/connections/mail", async (MailTestInput input, HttpContext c, ConnectionDiagnostics tests, IStore store) => { await store.Audit(Actor(c), "connection.mail.request", input.Recipient, input.Backup ? "Backup" : "Microsoft", c.RequestAborted); await tests.TestMail(input.Recipient, input.Backup, c.RequestAborted); await store.Audit(Actor(c), "connection.mail.accepted", input.Recipient, "Provider accepted; inbox delivery not verified", c.RequestAborted); return Results.Ok(new { message = "Sağlayıcı gönderimi kabul etti. Gelen kutusunu ayrıca kontrol edin." }); }).RequireAuthorization("Admin");
api.MapGet("/dependencies", async (HttpContext c,IStore store) => Results.Ok(await store.DependencyHealth(c.RequestAborted))).RequireAuthorization("Admin");
api.MapPost("/dependencies/check", async (HttpContext c,IStore store,DependencyWorker worker) => { if(connection.Demo) throw new ArgumentException("Demo modunda dış kaynaklara kontrol isteği gönderilmez."); if(!(await store.Settings(c.RequestAborted)).UpdateChecksEnabled)throw new ArgumentException("Önce bağımlılık kontrollerini etkinleştirin."); worker.Wake();await store.Audit(Actor(c),"dependency.request","installed-catalog","Manual request",c.RequestAborted);return Results.Accepted(); }).RequireAuthorization("Admin");
api.MapGet("/panel-access", async (HttpContext c, IStore store, int page = 1, string? actor = null) => Results.Ok(await store.PanelAccessLog(Math.Clamp(page, 1, 10000), actor, c.RequestAborted))).RequireAuthorization("Admin");
var previewGate = new SemaphoreSlim(1);
api.MapPost("/response/preview", async (PreviewInput input, HttpContext c, IStore store) => {
    if (!await previewGate.WaitAsync(0, c.RequestAborted)) return Results.StatusCode(429);
    try {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(c.RequestAborted); timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var saved = await store.Settings(timeout.Token); var settings = input.Settings ?? saved; settings.Validate();
        var at = input.At.ToUniversalTime(); var now = DateTimeOffset.UtcNow;
        if (at > now || at < now.AddDays(-saved.RawRetentionDays)) throw new ArgumentException("Ön izleme zamanı saklama aralığında ve geçmişte olmalı.");
        var history = await store.DetectionHistory(connection.TenantId, settings, at, timeout.Token, 100000);
        var report = PanelPolicy.Preview(history, settings, at, Actor(c), connection.Demo, !string.IsNullOrEmpty(connection.ResponseClientId));
        await store.Audit(Actor(c), "response.preview", "rules", $"At={at:O}; evidence={history.Count}; events={report.Events.Length}; draft={input.Settings != null}", timeout.Token);
        return Results.Ok(report);
    } finally { previewGate.Release(); }
}).RequireAuthorization("Admin");
api.MapFallback(() => Results.NotFound());
var staticPath = Path.Combine(app.Environment.ContentRootPath, "wwwroot");
if (Directory.Exists(staticPath)) { app.UseDefaultFiles(); app.UseStaticFiles(); app.MapFallbackToFile("index.html"); }
await app.RunAsync();
public sealed record StatusChange(IncidentStatus Status, string Note);
public sealed record ResponseInput(string UserId);

public sealed record RenewalInput(string Period);
public sealed record MailTestInput(string Recipient, bool Backup);

public partial class Program { }
