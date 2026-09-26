namespace GreenLand.Application.Common.HealthChecks;

/// <summary>
/// In-memory "last successful tick" record for the plain <c>BackgroundService</c> pollers that have no
/// other operational visibility (spec P2 gap-analysis finding: "no visibility into background-job
/// health" -- Hangfire-scheduled jobs already have a real dashboard at <c>/hangfire</c>; <b>none of these
/// do</b>). A poller calls <see cref="RecordSuccess"/> once per successful tick; a paired
/// <see cref="Microsoft.Extensions.Diagnostics.HealthChecks.IHealthCheck"/> reads it back via
/// <see cref="GetLastSuccessUtc"/> to decide whether the poller is still alive. Deliberately in-memory,
/// not persisted -- a restart naturally resets it to "never run yet," which is the honest state.
///
/// <para>
/// <b>Five pollers use this, not two</b> (HIS-165). The doc above said "these two" because the workflow email
/// dispatcher and timer processor were the first; <c>ReservationExpiryHostedService</c>,
/// <c>FirstDoseSweepHostedService</c> and <c>StockExpiryHostedService</c> now record here as well. The sixth
/// <c>BackgroundService</c>, the outbox dispatcher, is watched instead by <see cref="OutboxHealthCheck"/>,
/// which reads the backlog it is supposed to be draining -- a stronger signal than a heartbeat, because a
/// dispatcher that ticks without draining anything is also broken.
/// </para>
///
/// <para>
/// <b>And the thing a later reader most needs to know: this process runs scheduled work on TWO mechanisms.</b>
/// These <c>BackgroundService</c> pollers are one; <b>Hangfire</b> recurring jobs registered in
/// <c>Program.cs</c> are the other, with their own dashboard, storage and retry behaviour. Finding one and
/// assuming it is the only one is the mistake this paragraph exists to prevent.
/// </para>
/// </summary>
public interface IWorkflowHeartbeat
{
    void RecordSuccess(string jobName);

    DateTimeOffset? GetLastSuccessUtc(string jobName);
}
