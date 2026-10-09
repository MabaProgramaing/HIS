using GreenLand.Application.Common.Interfaces;

namespace GreenLand.Application.Common.HealthChecks;

/// <summary>
/// Reports whether the stock-reservation expiry sweep is still running (HIS-165).
///
/// <para>
/// Stock held by a lapsed reservation is stock nobody can use and nobody is watching. If this sweep dies, the
/// warehouse simply gets quieter: no error, no failed request, just reservations that never come back. The
/// five-minute interval lives here rather than in the poller so the check cannot be judging the sweep against
/// a cadence the sweep no longer keeps.
/// </para>
/// </summary>
public sealed class ReservationExpiryHeartbeatHealthCheck(
    IWorkflowHeartbeat heartbeat, IDateTimeProvider dateTimeProvider)
    : SweepHeartbeatHealthCheck(heartbeat, dateTimeProvider)
{
    public const string JobName = "reservation-expiry-sweep";

    /// <summary>The sweep's cadence. <c>ReservationExpiryHostedService</c> times itself by this.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override string HeartbeatJobName => JobName;

    protected override string DisplayName => "Stock reservation expiry sweep";

    protected override TimeSpan PollInterval => Interval;
}

/// <summary>
/// Reports whether the first-dose sweep is still running (HIS-165).
///
/// <para>
/// <b>This is the one where silence is most dangerous.</b> The sweep exists precisely because the case it
/// catches produces no event: a first dose that is verified, dispensed and then simply never given raises
/// nothing at all, so the only way to notice it is to go and look. A dead sweep therefore looks exactly like
/// a ward where every first dose was given on time.
/// </para>
/// </summary>
public sealed class FirstDoseSweepHeartbeatHealthCheck(
    IWorkflowHeartbeat heartbeat, IDateTimeProvider dateTimeProvider)
    : SweepHeartbeatHealthCheck(heartbeat, dateTimeProvider)
{
    public const string JobName = "first-dose-sweep";

    /// <summary>The sweep's cadence. <c>FirstDoseSweepHostedService</c> times itself by this.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override string HeartbeatJobName => JobName;

    protected override string DisplayName => "First-dose sweep";

    protected override TimeSpan PollInterval => Interval;
}

/// <summary>
/// Reports whether the stock expiry sweep is still running (HIS-165).
///
/// <para>
/// Expiry is measured in days, so this sweep is hourly and its thresholds are hours too — a check that
/// demanded a pass every five minutes here would be permanently unhealthy, which is why the thresholds are
/// multiples of each sweep's own interval rather than one figure for all three.
/// </para>
/// </summary>
public sealed class StockExpiryHeartbeatHealthCheck(
    IWorkflowHeartbeat heartbeat, IDateTimeProvider dateTimeProvider)
    : SweepHeartbeatHealthCheck(heartbeat, dateTimeProvider)
{
    public const string JobName = "stock-expiry-sweep";

    /// <summary>The sweep's cadence. <c>StockExpiryHostedService</c> times itself by this.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override string HeartbeatJobName => JobName;

    protected override string DisplayName => "Stock expiry sweep";

    protected override TimeSpan PollInterval => Interval;
}

/// <summary>Heartbeat check for <c>AppointmentReminderHostedService</c>.</summary>
public sealed class AppointmentReminderHeartbeatHealthCheck(
    IWorkflowHeartbeat heartbeat, IDateTimeProvider dateTimeProvider)
    : SweepHeartbeatHealthCheck(heartbeat, dateTimeProvider)
{
    public const string JobName = "appointment-reminder-sweep";

    /// <summary>The sweep's cadence. <c>AppointmentReminderHostedService</c> times itself by this.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override string HeartbeatJobName => JobName;

    protected override string DisplayName => "Appointment reminder sweep";

    protected override TimeSpan PollInterval => Interval;
}

public sealed class QueueTaskEscalationHeartbeatHealthCheck(
    IWorkflowHeartbeat heartbeat, IDateTimeProvider dateTimeProvider)
    : SweepHeartbeatHealthCheck(heartbeat, dateTimeProvider)
{
    public const string JobName = "queue-task-escalation-sweep";

    /// <summary>The sweep's cadence: a nursing task's lateness is measured in minutes.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override string HeartbeatJobName => JobName;

    protected override string DisplayName => "Queue task escalation sweep";

    protected override TimeSpan PollInterval => Interval;
}
