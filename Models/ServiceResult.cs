namespace PerformanceMonitoring.Models;

/// <summary>
/// Result returned by application services. Field-keyed errors let controllers
/// surface validation messages through ModelState without throwing exceptions
/// for ordinary user input mistakes.
/// </summary>
public sealed class ServiceResult
{
    private static readonly IReadOnlyDictionary<string, string[]> NoErrors =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

    public bool Succeeded { get; init; }

    public string Message { get; init; } = "";

    public IReadOnlyDictionary<string, string[]> Errors { get; init; } = NoErrors;

    public static ServiceResult Success(string message) => new()
    {
        Succeeded = true,
        Message = message
    };

    public static ServiceResult Failure(string message) => new()
    {
        Succeeded = false,
        Message = message
    };

    public static ServiceResult Failure(
        string message,
        IReadOnlyDictionary<string, string[]> errors) => new()
    {
        Succeeded = false,
        Message = message,
        Errors = errors
    };
}
