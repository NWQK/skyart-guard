using System.Net;
using System.Text;
using SkyartGuard.Core;
using SkyartGuard.Infrastructure;
namespace SkyartGuard.Tests;
public class DependencyTests
{
    sealed class Handler(Func<HttpRequestMessage,HttpResponseMessage> respond):HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)=>Task.FromResult(respond(request));
    }
    static HttpResponseMessage Json(string json)=>new(HttpStatusCode.OK){Content=new StringContent(json,Encoding.UTF8,"application/json")};
    [Fact]
    public async Task Checker_DistinguishesUpdatesAndSecurityFindings()
    {
        using var http=new HttpClient(new Handler(r=>r.RequestUri!.Host switch{
            "api.nuget.org"=>Json("{\"versions\":[\"11.0.0\",\"11.0.1\",\"12.0.0-preview\"]}"),
            "registry.npmjs.org"=>Json("{\"version\":\"19.3.2\"}"),
            "api.osv.dev"=>Json("{\"results\":[{}, {\"vulns\":[{\"id\":\"GHSA-test-1234\"}]}]}"),
            _=>throw new InvalidOperationException("Unexpected host")
        }));
        var checker=new DependencyChecker(http,[new("NuGet","Microsoft.Bcl.Cryptography","11.0.1",true),new("npm","react","19.3.1",true)]);
        var report=await checker.Check(TestContext.Current.CancellationToken);
        Assert.True(report.VulnerabilityScanComplete);Assert.False(report.Packages[0].UpdateAvailable);Assert.True(report.Packages[1].UpdateAvailable);
        var finding=Assert.Single(report.Findings);Assert.Equal("react",finding.Package);Assert.Equal("Unknown",finding.Severity);
    }
    [Fact]
    public async Task Checker_FailedSecuritySourceNeverClaimsCleanScan()
    {
        using var http=new HttpClient(new Handler(r=>r.RequestUri!.Host=="api.osv.dev"?new(HttpStatusCode.ServiceUnavailable):Json("{\"versions\":[\"11.0.1\"]}")));
        var report=await new DependencyChecker(http,[new("NuGet","Npgsql","11.0.0",true)]).Check(TestContext.Current.CancellationToken);
        Assert.False(report.VulnerabilityScanComplete);Assert.NotEmpty(report.Errors);
    }
    [Fact]
    public async Task Checker_RejectsOversizedAndMalformedSecurityResponses()
    {
        using var http=new HttpClient(new Handler(r=>r.RequestUri!.Host=="api.osv.dev"?Json("{\"results\":[]}"):new(HttpStatusCode.OK){Content=new ByteArrayContent(new byte[2*1024*1024+1])}));
        var report=await new DependencyChecker(http,[new("NuGet","Npgsql","11.0.0",true)]).Check(TestContext.Current.CancellationToken);
        Assert.False(report.VulnerabilityScanComplete);Assert.Equal("InvalidDataException",Assert.Single(report.Packages).Error);
    }
    [Theory]
    [InlineData("11.0.1","11.0.0",true)]
    [InlineData("11.0.1","11.0.1",false)]
    [InlineData("11.0.1","12.0.0",false)]
    public void VersionOrdering(string latest,string installed,bool expected)=>Assert.Equal(expected,DependencyChecker.IsNewer(latest,installed));
    [Fact]
    public void PeriodBoundsAreValidated()=>Assert.Throws<ArgumentException>(()=>new MonitorSettings{UpdateCheckHours=0}.Validate());
}
