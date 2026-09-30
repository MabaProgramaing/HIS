using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Integrations.Webhooks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Common.HealthChecks;

/// <summary>
/// Reports whether the outbound webhook dispatcher (spec §98) is still sending.
///
/// <para>
/// A dead dispatcher is silent in the way the other sweeps are: deliveries stay queued, nothing errors, and the
/// subscriber simply stops hearing from us. So it takes the same heartbeat rule as they do.
/// </para>
///
/// <para>
/// <b>Except when webhooks are switched off.</b> With no signing key the dispatcher exits at startup on purpose,
/// so "no recent pass" is its correct state there -- reporting that as Degraded would stay Degraded forever and
/// teach whoever is on call to ignore this check. Switched off is Healthy, and says so.
/// </para>
/// </summary>
public sealed class WebhookDeliveryHeartbeatHealthCheck(
    IWorkflowHeartbeat heartbeat, IDateTimeProvider dateTimeProvider, IOptions<WebhookOptions> options)
    : IHealthCheck
{
    public const string JobName = "webhook-delivery";

    /// <summary>The dispatcher's cadence. <c>WebhookDeliveryHostedService</c> times itself by this.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(10);

    private readonly Sweep _sweep = new(heartbeat, dateTimeProvider);

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        options.Value.IsConfigured
            ? _sweep.CheckHealthAsync(context, cancellationToken)
            : Task.FromResult(HealthCheckResult.Healthy("Webhooks are switched off: Webhooks:SigningKey is not set."));

    private sealed class Sweep(IWorkflowHeartbeat heartbeat, IDateTimeProvider dateTimeProvider)
        : SweepHeartbeatHealthCheck(heartbeat, dateTimeProvider)
    {
        protected override string HeartbeatJobName => JobName;

        protected override string DisplayName => "Webhook dispatcher";

        protected override TimeSpan PollInterval => Interval;
    }
}
