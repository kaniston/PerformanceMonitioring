namespace PerformanceMonitoring.Services;

/// <summary>
/// Raised when a requested machine does not exist in the active dataset. The
/// dashboard controller maps this to a 404 rather than a 500 response.
/// </summary>
public sealed class MachineNotFoundException : Exception
{
    public MachineNotFoundException(string machineId)
        : base($"Machine '{machineId}' was not found.")
    {
        MachineId = machineId;
    }

    public string MachineId { get; }
}
