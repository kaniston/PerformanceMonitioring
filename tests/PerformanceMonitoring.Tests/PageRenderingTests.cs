using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace PerformanceMonitoring.Tests;

/// <summary>
/// HTTP-level checks against the real application pipeline. Requests read the configured
/// Neon database through the normal repositories; no test writes data.
///
/// Authentication is replaced by a test-only handler so the protected MVC pages can be
/// rendered without inventing a production user or bypassing authorization in the app.
/// </summary>
public sealed class PageRenderingTests
{
    private static WebApplicationFactory<Program> CreateFactory(bool authenticated) =>
        new AuthFactory(authenticated);

    [Theory]
    [InlineData("/Dashboard")]
    [InlineData("/Analytics")]
    [InlineData("/Reports")]
    [InlineData("/Alerts")]
    [InlineData("/Machines")]
    [InlineData("/Production/Create")]
    [InlineData("/Downtime/Create")]
    [InlineData("/Settings")]
    public async Task AnonymousRequest_RedirectsToLogin(string route)
    {
        using var factory = CreateFactory(authenticated: false);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var response = await client.GetAsync(route);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData("/Dashboard", "Shift performance")]
    [InlineData("/Analytics", "OEE analytics &amp; loss analysis")]
    [InlineData("/Reports", "Production reports")]
    [InlineData("/Alerts", "Alert centre")]
    [InlineData("/Machines", "Plant assets")]
    [InlineData("/Production/Create", "Production entry")]
    [InlineData("/Downtime/Create", "Downtime entry")]
    [InlineData("/Settings", "held in memory for this session only")]
    public async Task AuthenticatedPage_RendersHtml(string route, string expectedMarker)
    {
        using var factory = CreateFactory(authenticated: true);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(route);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("text/html", response.Content.Headers.ContentType!.MediaType);
        Assert.Contains(expectedMarker, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HealthEndpoint_ReportsReadyWithoutLeakingConnectionDetails()
    {
        using var factory = CreateFactory(authenticated: false);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/ready");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"postgres\":\"ok\"", body, StringComparison.Ordinal);
        Assert.DoesNotContain("postgresql://", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Password", body, StringComparison.OrdinalIgnoreCase);
        Assert.True(response.Headers.Contains("X-Content-Type-Options"));
    }

    [Theory]
    [InlineData("/Reports/ExportCsv?reportType=OeeSummary")]
    [InlineData("/Dashboard/ExportCsv")]
    public async Task CsvExport_ReturnsCsvWithUtf8Preamble(string route)
    {
        using var factory = CreateFactory(authenticated: true);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(route);
        var bytes = await response.Content.ReadAsByteArrayAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        Assert.True(bytes.Length > 3);
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
    }

    /// <summary>
    /// Test host that keeps the real DI container and middleware, replaces only the
    /// authentication handler, and points the host at the web project directory.
    /// </summary>
    private sealed class AuthFactory(bool authenticated) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseContentRoot(FindProjectDirectory());

            if (!authenticated)
            {
                return;
            }

            builder.ConfigureTestServices(services =>
            {
                services
                    .AddAuthentication(options =>
                    {
                        options.DefaultAuthenticateScheme = TestAuthHandler.TestScheme;
                        options.DefaultChallengeScheme = TestAuthHandler.TestScheme;
                    })
                    .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                        TestAuthHandler.TestScheme,
                        _ => { });
            });
        }

        private static string FindProjectDirectory()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "PerformanceMonitoring.csproj")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            throw new InvalidOperationException("The web project directory could not be located.");
        }
    }

    /// <summary>Authenticates every request as a generic test principal.</summary>
    private sealed class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string TestScheme = "Test";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "qa-test-user")], TestScheme);
            var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), TestScheme);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
