using System.Net;
using System.Security.Claims;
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
if (args.Contains("--migrate"))
{
    await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("SKYART_MIGRATION_DATABASE") ?? connection.Database);
    await using var c = await db.OpenConnectionAsync();
    await using var tx = await c.BeginTransactionAsync();
    await using (var l = new NpgsqlCommand("SELECT pg_advisory_xact_lock(8192319)", c, tx))
        await l.ExecuteNonQueryAsync();
    foreach (var name in new[] { "001_initial.sql", "002_operations.sql", "003_delivery_performance.sql", "004_dependency_health.sql" })
    {
        using var stream = typeof(PgStore).Assembly.GetManifestResourceStream("SkyartGuard.Infrastructure." + name) ?? throw new InvalidOperationException("Migration resource missing.");
        using var reader = new StreamReader(stream);
        await using var cmd = new NpgsqlCommand(await reader.ReadToEndAsync(), c, tx);
        await cmd.ExecuteNonQueryAsync();
    }
    await tx.CommitAsync();
    Console.WriteLine("Schema version 4 ready.");
    return;
}
string authority = $"https://login.microsoftonline.com/{connection.TenantId}/v2.0";
string webClient = builder.Configuration["Entra:ClientId"] ?? "";
if (!connection.Demo && string.IsNullOrWhiteSpace(webClient)) throw new InvalidOperationException("Entra web application configuration required.");
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));
builder.Services.AddSingleton(connection);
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
var protection = builder.Services.AddDataProtection().SetApplicationName("SkyartGuard");
string keyPath = builder.Configuration["DataProtection:Path"] ?? Path.Combine(builder.Environment.ContentRootPath, "data-protection");
protection.PersistKeysToFileSystem(new DirectoryInfo(keyPath));
if (OperatingSystem.IsWindows()) protection.ProtectKeysWithDpapi(protectToLocalMachine: true);
builder.Services.AddAuthentication(o => { o.DefaultScheme = "Cookies"; o.DefaultChallengeScheme = connection.Demo ? "Cookies" : "Entra"; })
 .AddCookie("Cookies", o => { o.Cookie.Name = "__Host-SkyartGuard"; o.Cookie.HttpOnly = true; o.Cookie.SecurePolicy = CookieSecurePolicy.Always; o.Cookie.SameSite = SameSiteMode.Lax; o.ExpireTimeSpan = TimeSpan.FromHours(1); o.SlidingExpiration = false; o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; }; o.Events.OnRedirectToAccessDenied = c => { c.Response.StatusCode = 403; return Task.CompletedTask; }; })
 .AddOpenIdConnect("Entra", o => { o.Authority = authority; o.ClientId = connection.Demo ? "demo-disabled" : webClient; o.ClientSecret = builder.Configuration["Entra:ClientSecret"]; o.ResponseType = OpenIdConnectResponseType.Code; o.UsePkce = true; o.SaveTokens = false; o.MapInboundClaims = false; o.TokenValidationParameters.NameClaimType = "name"; o.TokenValidationParameters.RoleClaimType = "roles"; o.CallbackPath = "/signin-oidc"; o.Scope.Clear(); o.Scope.Add("openid"); o.Scope.Add("profile"); o.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always; o.NonceCookie.SecurePolicy = CookieSecurePolicy.Always; });
builder.Services.AddAuthorization(o => { o.AddPolicy("Read", p => p.RequireAuthenticatedUser().RequireRole("Skyart.Admin", "Skyart.Analyst", "Skyart.Viewer", "Skyart.ScopedViewer")); o.AddPolicy("Analyze", p => p.RequireRole("Skyart.Admin", "Skyart.Analyst")); o.AddPolicy("Admin", p => p.RequireRole("Skyart.Admin")); });
builder.Services.AddAntiforgery(o => { o.HeaderName = "X-CSRF-TOKEN"; o.Cookie.Name = "__Host-SkyartCsrf"; o.Cookie.SecurePolicy = CookieSecurePolicy.Always; o.Cookie.HttpOnly = true; });
builder.Services.AddRateLimiter(o => { o.RejectionStatusCode = 429; o.AddFixedWindowLimiter("api", x => { x.PermitLimit = 120; x.Window = TimeSpan.FromMinutes(1); x.QueueLimit = 0; }); });
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 128 * 1024);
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
app.UseAuthorization();
app.UseRateLimiter();
app.MapGet("/health/live", () => Results.Ok(new { status = "alive" }));
app.MapGet("/health/ready", async (IStore store, HealthState health) => { try { var settings = await store.Settings(CancellationToken.None); return health.LastCollection != null && DateTimeOffset.UtcNow - health.LastCollection < TimeSpan.FromMinutes(settings.StaleAfterMinutes) ? Results.Ok(new { status = "ready" }) : Results.StatusCode(503); } catch { return Results.StatusCode(503); } });
app.MapGet("/auth/info", (HttpContext c) => Results.Ok(new { authenticated = c.User.Identity?.IsAuthenticated ?? false, name = c.User.Identity?.Name, roles = c.User.FindAll("roles").Select(x => x.Value), demo = connection.Demo, scope = Scope(c) }));
app.MapGet("/auth/login", () => connection.Demo ? Results.NotFound() : Results.Challenge(new AuthenticationProperties { RedirectUri = "/" }, ["Entra"]));
app.MapGet("/auth/csrf", (HttpContext c, IAntiforgery anti) => Results.Ok(new { token = anti.GetAndStoreTokens(c).RequestToken }));
app.MapPost("/auth/demo", async (HttpContext c, IAntiforgery anti, IStore store) => { await anti.ValidateRequestAsync(c); if (!connection.Demo || !IPAddress.IsLoopback(c.Connection.RemoteIpAddress ?? IPAddress.None)) return Results.NotFound(); var identity = new ClaimsIdentity([new("name", "Skyart Demo"), new("oid", "demo-admin"), new("roles", "Skyart.Admin")], "Cookies", "name", "roles"); await c.SignInAsync("Cookies", new ClaimsPrincipal(identity)); await store.Audit("demo-admin", "auth.login", "demo", "Local demo session", c.RequestAborted); return Results.Ok(); });
app.MapPost("/auth/logout", async (HttpContext c, IAntiforgery anti) => { await anti.ValidateRequestAsync(c); await c.SignOutAsync("Cookies"); return Results.Ok(); });
var api = app.MapGroup("/api").RequireAuthorization("Read").RequireRateLimiting("api");
api.AddEndpointFilter(async (context, next) => { if (HttpMethods.IsPost(context.HttpContext.Request.Method) || HttpMethods.IsPut(context.HttpContext.Request.Method) || HttpMethods.IsDelete(context.HttpContext.Request.Method)) await context.HttpContext.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context.HttpContext); return await next(context); });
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
api.MapPut("/incidents/{id:guid}", async (Guid id, StatusChange input, HttpContext c, IStore store) => { if (input.Note.Length > 2000 || !Enum.IsDefined(input.Status)) throw new ArgumentException("Geçersiz durum/not."); await store.UpdateIncident(id, input.Status, input.Note, Actor(c), c.RequestAborted); return Results.Ok(); }).RequireAuthorization("Analyze");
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
var staticPath = Path.Combine(app.Environment.ContentRootPath, "wwwroot");
if (Directory.Exists(staticPath)) { app.UseDefaultFiles(); app.UseStaticFiles(); app.MapFallbackToFile("index.html"); }
await app.RunAsync();
public sealed record StatusChange(IncidentStatus Status, string Note);
public sealed record ResponseInput(string UserId);

public sealed record RenewalInput(string Period);
public sealed record MailTestInput(string Recipient, bool Backup);
