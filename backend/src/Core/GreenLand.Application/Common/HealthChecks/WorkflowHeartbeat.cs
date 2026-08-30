using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Common.HealthChecks;

/// <summary>Thread-safe singleton: <see cref="RecordSuccess"/> runs on a background poller's own thread,
/// <see cref="GetLastSuccessUtc"/> runs on a health-check request thread, concurrently.</summary>
public sealed class WorkflowHeartbeat(IDateTimeProvider dateTimeProvider) : IWorkflowHeartbeat
{
    private readonly Dictionary<string, DateTimeOffset> _lastSuccessUtc = [];
    private readonly Lock _lock = new();

    public void RecordSuccess(string jobName)
    {
        lock (_lock)
        {
            _lastSuccessUtc[jobName] = dateTimeProvider.UtcNow;
        }
    }

    public DateTimeOffset? GetLastSuccessUtc(string jobName)
    {
        lock (_lock)
        {
            return _lastSuccessUtc.TryGetValue(jobName, out var value) ? value : null;
        }
    }
}
