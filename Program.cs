using System.Net.Sockets;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.Authorization;
using Npgsql;
using PerformanceMonitoring.Configuration;
using PerformanceMonitoring.Data.Neon;
using PerformanceMonitoring.Repositories.Implementations;
using PerformanceMonitoring.Repositories.Interfaces;
using PerformanceMonitoring.Services;
using PerformanceMonitoring.Services.Interfaces;
using PerformanceMonitoring.Services.Neon;

// The Neon CLI writes DATABASE_URL and NEON_AUTH_BASE_URL to the git-ignored .env.local
// file. Capture any values that are already exported so the startup log can say which
// source actually wins: process environment variables are never overridden by the files.
var databaseUrlSetBeforeFileLoad = Environment.GetEnvironmentVariable(NeonConnectionConfiguration.VariableName);
var environmentFiles = EnvironmentFileLoader.Load();

// Throws a secret-free, actionable message when DATABASE_URL is missing, malformed,
// still a placeholder, or lacks a host, database, user or password.
var databaseConfiguration = NeonConnectionConfiguration.Load(databaseUrlSetBeforeFileLoad, environmentFiles);

var neonAuthBaseUrl = Environment.GetEnvironmentVariable("NEON_AUTH_BASE_URL")
    ?? throw new InvalidOperationException(
        "NEON_AUTH_BASE_URL is not set. Set it from the branch's Neon Auth URL, " +
        "for example https://<endpoint>.neonauth.<region>.aws.neon.tech/<database>/auth.");
if (!Uri.TryCreate(neonAuthBaseUrl, UriKind.Absolute, out var neonAuthUri) ||
    (neonAuthUri.Scheme != Uri.UriSchemeHttps && neonAuthUri.Scheme != Uri.UriSchemeHttp))
{
    throw new InvalidOperationException("NEON_AUTH_BASE_URL must be an absolute HTTP or HTTPS URL.");
}

var builder = WebApplication.CreateBuilder(args);

// MVC and strongly typed configuration.
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AuthorizeFilter()));
builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = NeonSessionAuthenticationHandler.SchemeName;
        options.DefaultChallengeScheme = NeonSessionAuthenticationHandler.SchemeName;
    })
    .AddScheme<AuthenticationSchemeOptions, NeonSessionAuthenticationHandler>(
        NeonSessionAuthenticationHandler.SchemeName,
        _ => { });
builder.Services.AddAuthorization();

var dataSource = NeonDatabase.CreateDataSource(databaseConfiguration);
builder.Services.AddSingleton(dataSource);
builder.Services.AddSingleton(databaseConfiguration);
builder.Services.AddSingleton(new NeonAuthConfiguration(neonAuthBaseUrl));
builder.Services.AddSingleton<NeonDatabaseInitializer>();
builder.Services.AddHttpClient("NeonAuthApi", client =>
    client.Timeout = TimeSpan.FromSeconds(8));

builder.Services
    .AddOptions<OeeSettings>()
    .Bind(builder.Configuration.GetSection(OeeSettings.SectionName))
    .Validate(
        settings =>
            settings.TargetOeePercent is > 0 and <= 100 &&
            settings.WarningOeePercent >= 0 &&
            settings.WarningOeePercent < settings.TargetOeePercent,
        "OEE target must be greater than zero and the warning threshold must sit below it.")
    .Validate(
        settings =>
            settings.AvailabilityWarningPercent < settings.AvailabilityTargetPercent &&
            settings.PerformanceWarningPercent < settings.PerformanceTargetPercent &&
            settings.QualityWarningPercent < settings.QualityTargetPercent,
        "Each component warning threshold must be lower than its target.")
    .Validate(
        settings =>
            settings.ScrapWarningPercent >= 0 &&
            settings.ScrapCriticalPercent > settings.ScrapWarningPercent,
        "Scrap thresholds must be positive and ordered from warning to critical.")
    .Validate(
        settings =>
            settings.DowntimeWarningPercent >= 0 &&
            settings.DowntimeCriticalPercent > settings.DowntimeWarningPercent,
        "Downtime thresholds must be positive and ordered from warning to critical.")
    .ValidateOnStart();

builder.Services
    .AddOptions<AlertSettings>()
    .Bind(builder.Configuration.GetSection(AlertSettings.SectionName))
    .Validate(
        settings =>
            settings.OeeWarningPercent is > 0 and <= 100 &&
            settings.OeeCriticalPercent >= 0 &&
            settings.OeeCriticalPercent < settings.OeeWarningPercent,
        "The OEE alert warning threshold must be above the critical threshold.")
    .Validate(
        settings =>
            settings.AvailabilityWarningPercent is > 0 and <= 100 &&
            settings.AvailabilityCriticalPercent >= 0 &&
            settings.AvailabilityCriticalPercent < settings.AvailabilityWarningPercent &&
            settings.PerformanceWarningPercent is > 0 and <= 100 &&
            settings.PerformanceCriticalPercent >= 0 &&
            settings.PerformanceCriticalPercent < settings.PerformanceWarningPercent &&
            settings.QualityWarningPercent is > 0 and <= 100 &&
            settings.QualityCriticalPercent >= 0 &&
            settings.QualityCriticalPercent < settings.QualityWarningPercent,
        "Each component alert warning threshold must be above its critical threshold.")
    .Validate(
        settings =>
            settings.DowntimeWarningMinutes > 0 &&
            settings.DowntimeCriticalMinutes > settings.DowntimeWarningMinutes,
        "Downtime alert limits must be positive and ordered from warning to critical.")
    .Validate(
        settings =>
            settings.RejectionWarningPercent >= 0 &&
            settings.RejectionCriticalPercent > settings.RejectionWarningPercent &&
            settings.RejectionCriticalPercent <= 100,
        "Rejection alert thresholds must be ordered from warning to critical.")
    .ValidateOnStart();

builder.Services
    .AddOptions<DashboardSettings>()
    .Bind(builder.Configuration.GetSection(DashboardSettings.SectionName))
    .Validate(
        settings => !string.IsNullOrWhiteSpace(settings.PlantName),
        "A plant display name is required.")
    .Validate(
        settings => settings.ShiftStartHour is >= 0 and <= 23,
        "Shift start hour must be between 0 and 23.")
    .Validate(
        settings => settings.ShiftDurationHours is >= 1 and <= 24,
        "Shift duration must be between 1 and 24 hours.")
    .ValidateOnStart();

// The calculator has no state and can be shared. Data access and orchestration
// are scoped now so they can become request-scoped database work later.
builder.Services.AddSingleton<OeeCalculator>();
builder.Services.AddSingleton<OeeMetricsFactory>();
builder.Services.AddSingleton<ILossAnalysisService, LossAnalysisService>();
builder.Services.AddSingleton<IReportCsvService, ReportCsvService>();

// Neon repositories persist machine, shift, production, and downtime records.
builder.Services.AddScoped<IMachineRepository, NeonMachineRepository>();
builder.Services.AddScoped<IProductionRecordRepository, NeonProductionRecordRepository>();
builder.Services.AddScoped<IDowntimeRecordRepository, NeonDowntimeRecordRepository>();
builder.Services.AddScoped<IShiftRepository, NeonShiftRepository>();

// Application services own validation and business rules.
builder.Services.AddScoped<IShiftService, ShiftService>();
builder.Services.AddScoped<IMachineService, MachineService>();
builder.Services.AddScoped<IProductionEntryService, ProductionEntryService>();
builder.Services.AddScoped<IDowntimeService, DowntimeService>();

// The deterministic sample provider remains available as the fallback. The
// repository-backed wrapper uses entered records only when a full date/shift
// selection has them, so sample and entered records are never mixed.
builder.Services.AddScoped<SampleDataProvider>();
builder.Services.AddScoped<ISampleDataProvider, RepositoryBackedSampleDataProvider>();
builder.Services.AddScoped<IOeeRangeService, OeeRangeService>();
builder.Services.AddScoped<IOEEService, OEEService>();

// Day 4 analytics, alerting and reporting. Demonstration targets, alert rules
// and generated alerts are process-local only; external notifications are not configured.
builder.Services.AddSingleton<IDemoTargetService, DemoTargetStore>();
builder.Services.AddSingleton<DemoAlertRuleStore>();
builder.Services.AddSingleton<InMemoryAlertStore>();
builder.Services.AddSingleton<ISettingsStore, SettingsStore>();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
builder.Services.AddScoped<IAlertService, AlertService>();
builder.Services.AddScoped<IReportService, ReportService>();

var app = builder.Build();

app.Logger.LogInformation(
    "Neon PostgreSQL target {DatabaseTarget}. Configuration source: {ConfigurationSource}.",
    databaseConfiguration.Describe(),
    databaseConfiguration.Source);

try
{
    await app.Services.GetRequiredService<NeonDatabaseInitializer>().InitializeAsync();
}
catch (Exception exception) when (exception is NpgsqlException or SocketException or TimeoutException)
{
    // Keep the original exception as the inner exception, but lead with the host, the
    // configuration source and the fix instead of a bare "No such host is known".
    app.Logger.LogCritical(exception, "Neon PostgreSQL initialization failed.");
    throw new InvalidOperationException(
        NeonDatabase.BuildStartupFailureMessage(databaseConfiguration, exception),
        exception);
}

// Azure App Service (and most PaaS) terminates TLS at the edge and forwards requests over
// HTTP with X-Forwarded-* headers. Trust them so Request.Scheme/Host reflect the public
// origin: this keeps HTTPS redirection, HSTS and the Secure cookie flag correct.
// Known networks/proxies are cleared because App Service's front-end IPs are not fixed.
var forwardedHeadersOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
};
forwardedHeadersOptions.KnownIPNetworks.Clear();
forwardedHeadersOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedHeadersOptions);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

// Baseline browser hardening. A full Content-Security-Policy is not set here because
// the dashboard, analytics and report pages embed JSON payloads for Chart.js; adding
// nonce-based script rules is tracked as a deployment follow-up in docs/KNOWN_LIMITATIONS.md.
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "no-referrer";
    headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// .NET 10 static-asset pipeline with fingerprinting.
app.MapStaticAssets();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();

// Exposed so WebApplicationFactory-based integration tests can boot the real pipeline.
public partial class Program;
