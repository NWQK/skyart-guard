using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using System.Text.Json;
using System.Text;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using SkyartGuard.Core;
using SkyartGuard.Infrastructure;
namespace SkyartGuard.Tests;

public sealed class PanelSecurityTests
{
    static CancellationToken Ct => TestContext.Current.CancellationToken;
    static string Database => Environment.GetEnvironmentVariable("SKYART_TEST_DATABASE") ?? throw new InvalidOperationException("Isolated DB required.");
    static readonly Guid Tenant = Guid.Parse("11111111-1111-4111-8111-111111111111");
    [Fact]
    public void Preview_UsesSameSafetyRulesAndNeverCallsResponder()
    {
        var now = DateTimeOffset.UtcNow;
        var rule = new DetectionRule { Name = "Preview rule", Kind = RuleKind.FailedUser, Threshold = 1, Mode = ResponseMode.Automatic };
        var settings = new MonitorSettings { EmergencyStop = false, Rules = [rule] };
        SignInLog log = new() { Id = "preview-evidence", TenantId = Tenant, UserId = "user", OccurredAt = now.AddSeconds(-1), ErrorCode = 50126 };
        var report = PanelPolicy.Preview([log], settings, now, "admin", false, true);
        var account = Assert.Single(Assert.Single(report.Events).Accounts);
        Assert.Null(account.ManualBlock); Assert.NotNull(account.AutomaticBlock);
        Assert.NotNull(Assert.Single(Assert.Single(PanelPolicy.Preview([log], settings with { ProtectedUserIds = ["user"] }, now, "admin", false, true).Events).Accounts).ManualBlock);
        Assert.NotNull(Assert.Single(Assert.Single(PanelPolicy.Preview([log], settings, now, "user", false, true).Events).Accounts).ManualBlock);
        Assert.Throws<ArgumentException>(() => new MonitorSettings { PanelLoginRecipients = ["bad-email"] }.Validate());
    }
    [Fact]
    public async Task Access_LoginAndMailAreAtomic_AndSqlPayloadIsData()
    {
        await using var db = NpgsqlDataSource.Create(Database); var store = new PgStore(db);
        var original = await store.Settings(Ct);
        string actor = "audit-' OR 1=1 -- " + Guid.NewGuid();
        try
        {
            Assert.True(await store.SaveSettings(original with { PanelLoginRecipients = ["it-panel@example.com"] }, "test", Ct));
            var access = new PanelAccess(Guid.NewGuid(), DateTimeOffset.UtcNow, actor, "login", "127.0.0.1", "<script>alert(1)</script>", "opaque-session", null, "GET", "/signin-oidc", 200);
            await store.RecordPanelAccess(access, Ct);
            var records = await store.PanelAccessLog(1, actor, Ct);
            Assert.Equal(access, Assert.Single(records.Items));
            await using var c = await db.OpenConnectionAsync(Ct);
            await using var q = new NpgsqlCommand("SELECT count(*) FROM outbox WHERE event_key=@k AND recipient='it-panel@example.com'", c); q.Parameters.AddWithValue("k", "panel-login:" + access.Id);
            Assert.Equal(1L, await q.ExecuteScalarAsync(Ct));
            Assert.Empty((await store.PanelAccessLog(1, "' OR 1=1 --", Ct)).Items);
        }
        finally { var current = await store.Settings(Ct); await store.SaveSettings(original with { Version = current.Version }, "restore-test", Ct); }
    }
    [Fact]
    public async Task Http_RolesCsrfIdorMethodsSqlAndForwardedIpAreEnforced()
    {
        Environment.SetEnvironmentVariable("Guard__Database", Database);
        Environment.SetEnvironmentVariable("Guard__TenantId", Tenant.ToString());
        Environment.SetEnvironmentVariable("Guard__Demo", "true");
        await using var factory = new TestApp();
        var opts = factory.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get("Entra");
        async Task<TicketReceivedContext> Ticket(string role) {
            var principal = new ClaimsPrincipal(new ClaimsIdentity([new("oid", "33333333-3333-4333-8333-333333333333"), new("roles", role)], "Entra", "oid", "roles"));
            var http = new DefaultHttpContext { RequestServices = factory.Services, User = principal }; http.Response.Body = new MemoryStream(); http.Request.Path = "/signin-oidc";
            var ctx = new TicketReceivedContext(http, new AuthenticationScheme("Entra", null, typeof(OpenIdConnectHandler)), opts, new AuthenticationTicket(principal, "Entra"));
            await opts.Events.OnTicketReceived(ctx); return ctx;
        }
        var rejected = await Ticket("Unassigned"); Assert.Equal(403, rejected.Response.StatusCode); Assert.True(rejected.Result?.Handled);
        var accepted = await Ticket("Skyart.Admin"); Assert.NotNull(accepted.Principal!.FindFirst("skyart_session"));
        using var admin = Client(factory, "Skyart.Admin");
        using var viewer = Client(factory, "Skyart.Viewer");
        using var scoped = Client(factory, "Skyart.ScopedViewer");
        using var none = Client(factory, "Unassigned");
        Assert.Equal(HttpStatusCode.Forbidden, (await none.GetAsync("/api/settings", Ct)).StatusCode);
        foreach (string path in new[] { "/api/settings", "/api/audit", "/api/panel-access", "/api/actions", "/api/dependencies" })
            Assert.Equal(HttpStatusCode.Forbidden, (await viewer.GetAsync(path, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync("/api/response/preview", new PreviewInput(DateTimeOffset.UtcNow, null), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/response/preview", new PreviewInput(DateTimeOffset.UtcNow, null), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/api/collect", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/api/response/preview", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await scoped.GetAsync("/api/logs", Ct)).StatusCode);
        await using var db = NpgsqlDataSource.Create(Database); var store = new PgStore(db);
        var settings = await store.Settings(Ct); var now = DateTimeOffset.UtcNow;
        var incident = new Incident { Fingerprint = Guid.NewGuid().ToString(), UserIds = [Guid.NewGuid().ToString()], LastSeen = now, FirstSeen = now, UpdatedAt = now };
        await store.UpsertIncident(incident, 30, settings with { Routes = [] }, Ct);
        Assert.Equal(HttpStatusCode.NotFound, (await scoped.GetAsync("/api/incidents/" + incident.Id, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/api/incidents/" + incident.Id, Ct)).StatusCode);
        var payload = await admin.GetFromJsonAsync<Page<SignInLog>>("/api/logs?user=" + Uri.EscapeDataString("' OR 1=1; DROP TABLE signins; --"), JsonDefaults.Options, Ct);
        Assert.Empty(payload!.Items);
        admin.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.254");
        await admin.GetAsync("/api/system", Ct);
        var access = await store.PanelAccessLog(1, "33333333-3333-4333-8333-333333333333", Ct);
        Assert.DoesNotContain(access.Items, a => a.Ip.Contains("203.0.113.254", StringComparison.Ordinal));
        var token = await admin.GetFromJsonAsync<System.Text.Json.JsonElement>("/auth/csrf", Ct);
        admin.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token.GetProperty("token").GetString());
        await using var c = await db.OpenConnectionAsync(Ct);
        async Task<long> Count(string table) { await using var q = new NpgsqlCommand("SELECT count(*) FROM " + table, c); return Convert.ToInt64(await q.ExecuteScalarAsync(Ct)); }
        long beforeActions = await Count("actions"), beforeOutbox = await Count("outbox"), beforeIncidents = await Count("incidents");
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsJsonAsync("/api/response/preview", new PreviewInput(now, settings), Ct)).StatusCode);
        Assert.Equal(beforeActions, await Count("actions")); Assert.Equal(beforeOutbox, await Count("outbox")); Assert.Equal(beforeIncidents, await Count("incidents"));
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/response/preview", new PreviewInput(now.AddYears(1), null), Ct)).StatusCode);
    }
    [Fact]
    public async Task EveryApiRoute_EnforcesAuthenticationRolesAndCsrf()
    {
        Environment.SetEnvironmentVariable("Guard__Database", Database);
        Environment.SetEnvironmentVariable("Guard__TenantId", Tenant.ToString());
        Environment.SetEnvironmentVariable("Guard__Demo", "true");
        await using var factory = new TestApp();
        using var anonymous = Client(factory, "");
        using var viewer = Client(factory, "Skyart.Viewer");
        using var analyst = Client(factory, "Skyart.Analyst");
        using var admin = Client(factory, "Skyart.Admin");
        using var warmup = await admin.GetAsync("/auth/info", Ct);
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.StartsWith("/api/", StringComparison.Ordinal) == true && e.Metadata.GetMetadata<HttpMethodMetadata>() != null).ToArray();
        Assert.Equal(22, endpoints.Length);
        foreach (var endpoint in endpoints)
        {
            var path = endpoint.RoutePattern.RawText!.Replace("{id:guid}", Guid.NewGuid().ToString());
            var policies = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy).ToArray();
            Assert.Contains("Read", policies);
            foreach (string method in endpoint.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods)
            {
                static HttpRequestMessage Request(string method, string path) => new(new HttpMethod(method), path) { Content = method == "GET" ? null : new StringContent("{}", Encoding.UTF8, "application/json") };
                using var unauth = await anonymous.SendAsync(Request(method, path), Ct);
                Assert.True(unauth.StatusCode == HttpStatusCode.Unauthorized, $"{method} {path}: anonymous {unauth.StatusCode}");
                if (policies.Contains("Admin") || policies.Contains("Analyze"))
                {
                    using var denied = await viewer.SendAsync(Request(method, path), Ct);
                    Assert.True(denied.StatusCode == HttpStatusCode.Forbidden, $"{method} {path}: viewer {denied.StatusCode}");
                }
                if (policies.Contains("Admin"))
                {
                    using var denied = await analyst.SendAsync(Request(method, path), Ct);
                    Assert.True(denied.StatusCode == HttpStatusCode.Forbidden, $"{method} {path}: analyst {denied.StatusCode}");
                }
                if (method is not ("GET" or "HEAD" or "OPTIONS"))
                {
                    using var rejected = await admin.SendAsync(Request(method, path), Ct);
                    Assert.True(rejected.StatusCode == HttpStatusCode.BadRequest, $"{method} {path}: missing CSRF {rejected.StatusCode}");
                }
            }
        }
    }
    [Fact]
    public async Task MalformedSettings_AreRejectedBeforePersistence()
    {
        Environment.SetEnvironmentVariable("Guard__Database", Database);
        Environment.SetEnvironmentVariable("Guard__TenantId", Tenant.ToString());
        Environment.SetEnvironmentVariable("Guard__Demo", "true");
        await using var factory = new TestApp();
        using var admin = Client(factory, "Skyart.Admin");
        var token = await admin.GetFromJsonAsync<JsonElement>("/auth/csrf", Ct);
        admin.DefaultRequestHeaders.Add("X-CSRF-TOKEN", token.GetProperty("token").GetString());
        var saved = await admin.GetFromJsonAsync<MonitorSettings>("/api/settings", JsonDefaults.Options, Ct);
        foreach (string field in new[] { "rules", "routes", "protectedUserIds", "panelLoginRecipients", "licenses", "digests", "escalationRecipients" })
        {
            var body = System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(saved, JsonDefaults.Options))!;
            body[field] = null;
            using var result = await admin.PutAsync("/api/settings", new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"), Ct);
            Assert.True(result.StatusCode == HttpStatusCode.BadRequest, $"null {field}: {result.StatusCode}");
        }
        var after = await admin.GetFromJsonAsync<MonitorSettings>("/api/settings", JsonDefaults.Options, Ct);
        Assert.Equal(saved!.Version, after!.Version);
        Assert.Equal(JsonSerializer.Serialize(saved, JsonDefaults.Options), JsonSerializer.Serialize(after, JsonDefaults.Options));
        using var note = await admin.PutAsync("/api/incidents/" + Guid.NewGuid(), new StringContent("{\"status\":\"Open\",\"note\":null}", Encoding.UTF8, "application/json"), Ct);
        Assert.Equal(HttpStatusCode.BadRequest, note.StatusCode);
    }
    [Fact]
    public void Settings_RejectMalformedNestedCollectionsAndNames()
    {
        MonitorSettings[] malformed = [
            new() { Rules = [null!] }, new() { Routes = [null!] }, new() { Licenses = [null!] }, new() { Digests = [null!] },
            new() { ProtectedUserIds = [null!] }, new() { ProtectedUserIds = [""] },
            new() { Rules = [new() { Name = "rule", IncludedUserIds = null! }] },
            new() { Rules = [new() { Name = null! }] },
            new() { Routes = [new() { Name = "route", Recipients = ["it@example.com"], UserIds = null! }] },
            new() { Licenses = [new() { Name = null!, Recipients = ["it@example.com"] }] },
            new() { Digests = [new() { Name = "digest", Recipients = null! }] },
            new() { StaleAfterMinutes = int.MaxValue }, new() { Version = int.MaxValue }
        ];
        foreach (var settings in malformed) Assert.Throws<ArgumentException>(settings.Validate);
    }
    [Fact]
    public async Task ProductionStartup_RejectsPrivilegedRuntimeIdentity()
    {
        string? previousDemo = Environment.GetEnvironmentVariable("Guard__Demo");
        string? previousDatabase = Environment.GetEnvironmentVariable("Guard__Database");
        string? previousTenant = Environment.GetEnvironmentVariable("Guard__TenantId");
        try {
            Environment.SetEnvironmentVariable("Guard__Database", Database);
            Environment.SetEnvironmentVariable("Guard__TenantId", Tenant.ToString());
            Environment.SetEnvironmentVariable("Guard__Demo", "false");
            await using var factory = new TestApp();
            var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
            Assert.Contains("Runtime database role must not be privileged", error.Message);
        } finally {
            Environment.SetEnvironmentVariable("Guard__Demo", previousDemo);
            Environment.SetEnvironmentVariable("Guard__Database", previousDatabase);
            Environment.SetEnvironmentVariable("Guard__TenantId", previousTenant);
        }
    }
    static HttpClient Client(TestApp app, string role)
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("X-Test-Role", role); return client;
    }
    sealed class TestApp : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureTestServices(s => {
                s.RemoveAll<IHostedService>();
                s.AddAuthentication(o => { o.DefaultAuthenticateScheme = "test-only"; o.DefaultChallengeScheme = "test-only"; o.DefaultForbidScheme = "test-only"; }).AddScheme<AuthenticationSchemeOptions, TestAuth>("test-only", _ => { });
            });
        }
    }
    // This handler and its trusted headers exist only in the test assembly, never in the deployed service.
    sealed class TestAuth(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var role = Request.Headers["X-Test-Role"].ToString();
            if (string.IsNullOrEmpty(role)) return Task.FromResult(AuthenticateResult.NoResult());
            var identity = new ClaimsIdentity([new("oid", "33333333-3333-4333-8333-333333333333"), new("roles", role)], Scheme.Name, "oid", "roles");
            return Task.FromResult(AuthenticateResult.Success(new(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
