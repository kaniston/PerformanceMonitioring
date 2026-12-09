using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using PerformanceMonitoring.Repositories.Interfaces;
using PerformanceMonitoring.Services.Neon;

namespace PerformanceMonitoring.Controllers;

[ApiController]
[AllowAnonymous]
[Route("health/ready")]
public sealed class NeonHealthController(
    IMachineRepository machineRepository,
    IShiftRepository shiftRepository,
    IProductionRecordRepository productionRecordRepository,
    IDowntimeRecordRepository downtimeRecordRepository,
    IHttpClientFactory httpClientFactory,
    NeonAuthConfiguration authConfiguration,
    ILogger<NeonHealthController> logger) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var databaseReady = false;
        var authReady = false;

        try
        {
            var machines = await machineRepository.GetAllAsync(cancellationToken);
            var shifts = await shiftRepository.GetAllAsync(cancellationToken);
            await productionRecordRepository.GetRecentAsync(1, cancellationToken);
            await downtimeRecordRepository.GetRecentAsync(1, cancellationToken);
            databaseReady = machines.Count > 0 && shifts.Count > 0;
        }
        catch (NpgsqlException exception)
        {
            logger.LogError(exception, "Neon PostgreSQL readiness check failed.");
        }

        try
        {
            using var response = await httpClientFactory
                .CreateClient("NeonAuthApi")
                .GetAsync(
                    new Uri($"{authConfiguration.BaseUrl.TrimEnd('/')}/get-session"),
                    cancellationToken);
            authReady = response.IsSuccessStatusCode;
            if (!authReady)
            {
                logger.LogWarning(
                    "Neon Auth readiness check returned HTTP {StatusCode}.",
                    (int)response.StatusCode);
            }
        }
        catch (HttpRequestException exception)
        {
            logger.LogError(exception, "Neon Auth readiness check could not reach the service.");
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Neon Auth readiness check timed out.");
        }

        var status = databaseReady && authReady
            ? StatusCodes.Status200OK
            : StatusCodes.Status503ServiceUnavailable;
        return StatusCode(status, new
        {
            status = databaseReady && authReady ? "ready" : "not_ready",
            postgres = databaseReady ? "ok" : "unavailable",
            auth = authReady ? "ok" : "unavailable"
        });
    }
}
