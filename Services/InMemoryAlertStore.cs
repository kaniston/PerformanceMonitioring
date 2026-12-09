using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services;

/// <summary>
/// Process-local alert store. Alerts are demonstration records only: they are
/// lost when the application restarts and are never sent to an external service.
/// </summary>
public sealed class InMemoryAlertStore
{
    private readonly object _sync = new();
    private readonly List<ProductionAlert> _alerts = [];

    public IReadOnlyList<ProductionAlert> GetAll()
    {
        lock (_sync)
        {
            return _alerts
                .OrderByDescending(alert => alert.TriggeredAt)
                .ThenBy(alert => alert.MachineCode, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }

    public ProductionAlert? GetById(string id)
    {
        lock (_sync)
        {
            return _alerts.FirstOrDefault(alert =>
                string.Equals(alert.Id, id, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// Adds the alert unless an unacknowledged alert already exists for the same
    /// machine, condition, production date and shift.
    /// </summary>
    public bool AddIfNotDuplicate(ProductionAlert alert)
    {
        lock (_sync)
        {
            var duplicate = _alerts.Any(existing =>
                !existing.IsAcknowledged &&
                string.Equals(existing.DuplicateKey, alert.DuplicateKey, StringComparison.OrdinalIgnoreCase));
            if (duplicate)
            {
                return false;
            }

            _alerts.Add(alert);
            return true;
        }
    }

    /// <summary>Returns the updated alert, or null when it does not exist / is already acknowledged.</summary>
    public ProductionAlert? Acknowledge(string id, DateTimeOffset acknowledgedAt)
    {
        lock (_sync)
        {
            var index = _alerts.FindIndex(alert =>
                string.Equals(alert.Id, id, StringComparison.OrdinalIgnoreCase));
            if (index < 0 || _alerts[index].IsAcknowledged)
            {
                return null;
            }

            var updated = _alerts[index].Acknowledge(acknowledgedAt);
            _alerts[index] = updated;
            return updated;
        }
    }

    public int CountUnacknowledged()
    {
        lock (_sync)
        {
            return _alerts.Count(alert => !alert.IsAcknowledged);
        }
    }

    public IReadOnlyList<ProductionAlert> GetRecent(int count)
    {
        lock (_sync)
        {
            return _alerts
                .OrderByDescending(alert => alert.TriggeredAt)
                .Take(Math.Max(0, count))
                .ToList();
        }
    }
}
