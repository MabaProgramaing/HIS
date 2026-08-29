namespace GreenLand.Application.Common.HealthChecks;

/// <summary>
/// In-memory "last successful tick" record for the plain <c>BackgroundService</c> pollers that have no
/// other operational visibility (spec P2 gap-analysis finding: "no visibility into background-job
/// health" -- Hangfire-scheduled jobs already have a real dashboard at <c>/hangfire</c>; these two do
/// not). A poller calls <see cref="RecordSuccess"/> once per successful tick; a paired
/// <see cref="Microsoft.Extensions.Diagnostics.HealthChecks.IHealthCheck"/> reads it back via
/// <see cref="GetLastSuccessUtc"/> to decide whether the poller is still alive. Deliberately in-memory,
/// not persisted -- a restart naturally resets it to "never run yet," which is the honest state.
/// </summary>
public interface IWorkflowHeartbeat
{
    void RecordSuccess(string jobName);

    DateTimeOffset? GetLastSuccessUtc(string jobName);
}
