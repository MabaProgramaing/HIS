using GreenLand.Application.Common.Interfaces;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace GreenLand.Application.Common.HealthChecks;

/// <summary>
/// The staleness arithmetic behind every sweep heartbeat check, written once (HIS-165).
///
/// <para>
/// <b>The risk is stated in this codebase's own words.</b> <see cref="OutboxHealthCheck"/>'s doc comment says
/// health checks covered only DB and Redis, with no visibility into the outbox backlog — <em>"the dispatcher
/// hosted service that drains it could die silently and nothing would notice"</em>. That is true of every
/// <c>BackgroundService</c> in this process, and three of the six had no heartbeat and no check:
/// <c>ReservationExpiryHostedService</c>, <c>FirstDoseSweepHostedService</c> and
/// <c>StockExpiryHostedService</c>. All three do work nobody else does — expired reservations hold stock
/// nobody can use, a first dose never given raises no event at all, and expiry is measured in days — so the
/// symptom of one dying is not an error but <b>a slow absence of work</b>, which is the hardest kind to spot.
/// </para>
///
/// <para>
/// <b>Why a base class rather than a fourth and fifth copy.</b> The existing pair
/// (<see cref="WorkflowEmailHeartbeatHealthCheck"/>, <see cref="WorkflowTimerHeartbeatHealthCheck"/>) each
/// spell the arithmetic out, and the second's doc comment is literally <em>"identical reasoning"</em> pointing
/// at the first. Three more copies would be five. From the registration site the shape is unchanged —
/// <c>AddCheck&lt;T&gt;("name", tags: ["ready"])</c> against a class with a <c>JobName</c> const — which is
/// the shape the Scope asked to reuse; what is shared is the subtraction, not the convention.
/// </para>
///
/// <para>
/// <b>The thresholds are multiples of the sweep's own interval</b>, declared beside its name so the poller and
/// its check cannot drift apart: <see cref="DegradedAfterPasses"/> missed passes is a warning,
/// <see cref="UnhealthyAfterPasses"/> is a fault. A bare "older than one interval" would flap on every pass —
/// the heartbeat is by definition up to one interval old, plus however long the work took. The existing pair
/// already implies this: a flat three minutes against a thirty-second poll is <b>six</b> intervals, which is
/// exactly the multiple used here for <c>Unhealthy</c>, so nothing new is being treated as broken; the
/// <c>Degraded</c> tier is an earlier warning that the existing pair does not have.
/// </para>
/// </summary>
public abstract class SweepHeartbeatHealthCheck(IWorkflowHeartbeat heartbeat, IDateTimeProvider dateTimeProvider)
    : IHealthCheck
{
    /// <summary>Two missed passes: late enough not to be one slow tick, early enough to act on.</summary>
    protected const int DegradedAfterPasses = 2;

    /// <summary>Six missed passes: at this point the sweep is not running.</summary>
    protected const int UnhealthyAfterPasses = 6;

    /// <summary>The heartbeat key, which is also what the poller records under.</summary>
    protected abstract string HeartbeatJobName { get; }

    /// <summary>How the sweep is named in the health response — read by whoever is on call, not by code.</summary>
    protected abstract string DisplayName { get; }

    /// <summary>The sweep's own poll interval. The poller reads the same constant.</summary>
    protected abstract TimeSpan PollInterval { get; }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var lastSuccessUtc = heartbeat.GetLastSuccessUtc(HeartbeatJobName);

        // Never yet run is Degraded, not Unhealthy, and not Healthy. A process that has just started has not
        // reached its first tick, so failing readiness here would fail every deployment; and reporting healthy
        // would mean a sweep that never runs at all looks the same as one that runs fine. The existing pair
        // makes the same call.
        if (lastSuccessUtc is null)
        {
            return Task.FromResult(HealthCheckResult.Degraded(
                $"{DisplayName} has not completed a successful pass yet."));
        }

        var age = dateTimeProvider.UtcNow - lastSuccessUtc.Value;

        var data = new Dictionary<string, object>
        {
            ["lastSuccessAtUtc"] = lastSuccessUtc.Value,
            ["pollIntervalSeconds"] = PollInterval.TotalSeconds,
            ["missedPasses"] = Math.Floor(age / PollInterval)
        };

        if (age > PollInterval * UnhealthyAfterPasses)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy(
                $"{DisplayName}'s last successful pass was {age.TotalSeconds:0}s ago, more than "
                + $"{UnhealthyAfterPasses} poll intervals -- it has stopped.",
                data: data));
        }

        if (age > PollInterval * DegradedAfterPasses)
        {
            return Task.FromResult(HealthCheckResult.Degraded(
                $"{DisplayName}'s last successful pass was {age.TotalSeconds:0}s ago, more than "
                + $"{DegradedAfterPasses} poll intervals.",
                data: data));
        }

        return Task.FromResult(HealthCheckResult.Healthy($"{DisplayName} is sweeping normally.", data));
    }
}
