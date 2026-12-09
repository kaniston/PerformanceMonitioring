using PerformanceMonitoring.Configuration;
using PerformanceMonitoring.Data.InMemory;
using PerformanceMonitoring.Repositories.Implementations;
using PerformanceMonitoring.Repositories.Interfaces;
using PerformanceMonitoring.Services;
using PerformanceMonitoring.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

// MVC and strongly typed configuration.
builder.Services.AddControllersWithViews();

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

// Day 3 database-ready abstraction. No database engine has been selected, so the
// repository contracts are backed by a process-local demonstration store. Replace
// these registrations with the approved provider's implementations later; no
// controller or OEE formula needs to change.
builder.Services.AddSingleton<DemoProductionDataStore>();
builder.Services.AddScoped<IMachineRepository, InMemoryMachineRepository>();
builder.Services.AddScoped<IProductionRecordRepository, InMemoryProductionRecordRepository>();
builder.Services.AddScoped<IDowntimeRecordRepository, InMemoryDowntimeRecordRepository>();
builder.Services.AddScoped<IShiftRepository, InMemoryShiftRepository>();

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
// and generated alerts are process-local only; no database or external
// notification service is connected.
builder.Services.AddSingleton<IDemoTargetService, DemoTargetStore>();
builder.Services.AddSingleton<DemoAlertRuleStore>();
builder.Services.AddSingleton<InMemoryAlertStore>();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
builder.Services.AddScoped<IAlertService, AlertService>();
builder.Services.AddScoped<IReportService, ReportService>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseAuthorization();

// .NET 10 static-asset pipeline with fingerprinting.
app.MapStaticAssets();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
