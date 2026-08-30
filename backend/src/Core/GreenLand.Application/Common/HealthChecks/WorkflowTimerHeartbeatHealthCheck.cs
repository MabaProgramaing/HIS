using GreenLand.Application.Common.Interfaces;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace GreenLand.Application.Common.HealthChecks;

/// <summary>See <see cref="WorkflowEmailHeartbeatHealthCheck"/>'s doc comment -- identical reasoning,
/// applied to the SLA/escalation/delay timer poller instead of the email dispatcher.</summary>
public sealed class WorkflowTimerHeartbeatHealthCheck(IWorkflowHeartbeat heartbeat, IDateTimeProvider dateTimeProvider) : IHealthCheck
{
    public const string JobName = "workflow-timer-processor";

    private static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(3);

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var lastSuccessUtc = heartbeat.GetLastSuccessUtc(JobName);

        if (lastSuccessUtc is null)
            return Task.FromResult(HealthCheckResult.Degraded("Workflow timer processor has not completed a successful tick yet."));

        var age = dateTimeProvider.UtcNow - lastSuccessUtc.Value;
        var data = new Dictionary<string, object> { ["lastSuccessAtUtc"] = lastSuccessUtc.Value };

        return Task.FromResult(age > StaleAfter
            ? HealthCheckResult.Degraded($"Workflow timer processor's last successful tick was {age.TotalSeconds:0}s ago.", data: data)
            : HealthCheckResult.Healthy("Workflow timer processor is ticking normally.", data));
    }
}
