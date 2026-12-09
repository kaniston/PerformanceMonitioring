using PerformanceMonitoring.Services;

namespace PerformanceMonitoring.Services.Interfaces;

/// <summary>
/// Supplies the fictional dataset used until a database is selected and
/// approved by the company. A future implementation can load the same models
/// from a repository without changing the OEE service or views.
/// </summary>
public interface ISampleDataProvider
{
    SampleDataset GetSampleDataset(string? shiftName = null, DateOnly? productionDate = null);
}
