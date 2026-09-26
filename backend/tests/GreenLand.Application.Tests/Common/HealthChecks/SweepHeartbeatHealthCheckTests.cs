using GreenLand.Application.Common.HealthChecks;
using GreenLand.Application.Tests.TestDoubles;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace GreenLand.Application.Tests.Common.HealthChecks;

/// <summary>
/// Three background sweeps could die silently, and this codebase already stated that exact risk in its own
/// words (HIS-165).
///
/// <para>
/// <see cref="OutboxHealthCheck"/>'s doc comment says health checks covered only DB and Redis, with no
/// visibility into the outbox backlog — <em>"the dispatcher hosted service that drains it could die silently
/// and nothing would notice"</em>. The same was true of <c>ReservationExpiryHostedService</c>,
/// <c>FirstDoseSweepHostedService</c> and <c>StockExpiryHostedService</c>: no heartbeat, no check, no
/// registration. <b>The symptom of one of these dying is not an error but a slow absence of work</b> —
/// reservations that never come back, expiry events nobody raises, and, worst, first doses that look as if
/// they were all given on time because the thing that notices they were not has stopped.
/// </para>
/// </summary>
public sealed class SweepHeartbeatHealthCheckTests
{
    private static readonly DateTimeOffset Now = new(2026, 3, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// The three sweeps, each with its own cadence, so every case below runs against all of them. The
    /// cadences differ by a factor of twelve — five minutes against an hour — which is the whole reason the
    /// thresholds are multiples of each sweep's interval rather than one figure shared by all.
    /// </summary>
    public static TheoryData<string, TimeSpan> Sweeps => new()
    {
        { ReservationExpiryHeartbeatHealthCheck.JobName, ReservationExpiryHeartbeatHealthCheck.Interval },
        { FirstDoseSweepHeartbeatHealthCheck.JobName, FirstDoseSweepHeartbeatHealthCheck.Interval },
        { StockExpiryHeartbeatHealthCheck.JobName, StockExpiryHeartbeatHealthCheck.Interval }
    };

    private static IHealthCheck CheckFor(string jobName, IWorkflowHeartbeat heartbeat, MutableDateTimeProvider clock) =>
        jobName switch
        {
            ReservationExpiryHeartbeatHealthCheck.JobName => new ReservationExpiryHeartbeatHealthCheck(heartbeat, clock),
            FirstDoseSweepHeartbeatHealthCheck.JobName => new FirstDoseSweepHeartbeatHealthCheck(heartbeat, clock),
            StockExpiryHeartbeatHealthCheck.JobName => new StockExpiryHeartbeatHealthCheck(heartbeat, clock),
            _ => throw new ArgumentOutOfRangeException(nameof(jobName), jobName, "Unknown sweep.")
        };

    [Theory]
    [MemberData(nameof(Sweeps))]
    public async Task ASweepThatHasJustPassed_IsHealthy(string jobName, TimeSpan interval)
    {
        var clock = new MutableDateTimeProvider(Now);
        var heartbeat = new WorkflowHeartbeat(clock);

        heartbeat.RecordSuccess(jobName);
        clock.UtcNow = clock.UtcNow.Add(interval);

        var result = await CheckFor(jobName, heartbeat, clock).CheckHealthAsync(new HealthCheckContext());

        // One interval old is the normal state of a heartbeat, not a warning: by definition the sweep is
        // between passes. A check that went Degraded here would be Degraded most of the time, and a check
        // that is usually Degraded tells nobody anything.
        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Theory]
    [MemberData(nameof(Sweeps))]
    public async Task ASweepThatHasMissedTwoPasses_IsDegraded(string jobName, TimeSpan interval)
    {
        var clock = new MutableDateTimeProvider(Now);
        var heartbeat = new WorkflowHeartbeat(clock);

        heartbeat.RecordSuccess(jobName);
        clock.UtcNow = clock.UtcNow.Add(interval * 3);

        var result = await CheckFor(jobName, heartbeat, clock).CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Degraded, result.Status);
        Assert.Contains("poll intervals", result.Description);
    }

    [Theory]
    [MemberData(nameof(Sweeps))]
    public async Task ASweepThatHasStopped_IsUnhealthy(string jobName, TimeSpan interval)
    {
        // The case the task exists for: this is what "died silently" looks like once it is no longer silent.
        var clock = new MutableDateTimeProvider(Now);
        var heartbeat = new WorkflowHeartbeat(clock);

        heartbeat.RecordSuccess(jobName);
        clock.UtcNow = clock.UtcNow.Add(interval * 7);

        var result = await CheckFor(jobName, heartbeat, clock).CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
        Assert.Contains("it has stopped", result.Description);
    }

    [Theory]
    [MemberData(nameof(Sweeps))]
    public async Task ASweepThatKeepsPassing_StaysHealthyAndThenFlipsWhenItStops(
        string jobName, TimeSpan interval)
    {
        // The acceptance's "stopping one in a test flips its check", written as the sequence it actually is:
        // several passes healthy, then the passes stop and nothing else changes.
        var clock = new MutableDateTimeProvider(Now);
        var heartbeat = new WorkflowHeartbeat(clock);
        var check = CheckFor(jobName, heartbeat, clock);

        for (var pass = 0; pass < 4; pass++)
        {
            heartbeat.RecordSuccess(jobName);
            clock.UtcNow = clock.UtcNow.Add(interval);

            Assert.Equal(HealthStatus.Healthy, (await check.CheckHealthAsync(new HealthCheckContext())).Status);
        }

        // The sweep dies here. No exception, no log, no failed request -- it simply stops recording.
        clock.UtcNow = clock.UtcNow.Add(interval * 2);
        Assert.Equal(HealthStatus.Degraded, (await check.CheckHealthAsync(new HealthCheckContext())).Status);

        clock.UtcNow = clock.UtcNow.Add(interval * 5);
        Assert.Equal(HealthStatus.Unhealthy, (await check.CheckHealthAsync(new HealthCheckContext())).Status);
    }

    [Theory]
    [MemberData(nameof(Sweeps))]
    public async Task ASweepThatHasNeverPassed_IsDegradedRatherThanUnhealthy(string jobName, TimeSpan interval)
    {
        _ = interval;

        var clock = new MutableDateTimeProvider(Now);

        var result = await CheckFor(jobName, new WorkflowHeartbeat(clock), clock)
            .CheckHealthAsync(new HealthCheckContext());

        // Degraded, not Unhealthy: a process that has just started has not reached its first pass, so failing
        // readiness here would fail every deployment. And not Healthy either, or a sweep that never runs at
        // all would look exactly like one that runs fine.
        Assert.Equal(HealthStatus.Degraded, result.Status);
        Assert.Contains("has not completed a successful pass yet", result.Description);
    }

    [Theory]
    [MemberData(nameof(Sweeps))]
    public async Task TheResponseCarriesTheNumbersSomebodyOnCallNeeds(string jobName, TimeSpan interval)
    {
        var clock = new MutableDateTimeProvider(Now);
        var heartbeat = new WorkflowHeartbeat(clock);

        heartbeat.RecordSuccess(jobName);
        clock.UtcNow = clock.UtcNow.Add(interval * 3);

        var result = await CheckFor(jobName, heartbeat, clock).CheckHealthAsync(new HealthCheckContext());

        // "Degraded" on its own starts an investigation. The interval says what the sweep was supposed to do,
        // the count says how far behind it is, and the timestamp says when it was last alright.
        Assert.Equal(interval.TotalSeconds, result.Data["pollIntervalSeconds"]);
        Assert.Equal(3d, result.Data["missedPasses"]);
        Assert.Equal(Now, result.Data["lastSuccessAtUtc"]);
    }

    [Fact]
    public async Task EachSweepIsJudgedOnItsOwnHeartbeat_NotAnotherSweepsPass()
    {
        // The keys are separate strings in one shared in-memory dictionary, so a copy-pasted JobName would
        // make one dead sweep invisible behind a live one -- and that mistake would be invisible too.
        var clock = new MutableDateTimeProvider(Now);
        var heartbeat = new WorkflowHeartbeat(clock);

        heartbeat.RecordSuccess(ReservationExpiryHeartbeatHealthCheck.JobName);
        clock.UtcNow = clock.UtcNow.Add(TimeSpan.FromMinutes(1));

        Assert.Equal(
            HealthStatus.Healthy,
            (await new ReservationExpiryHeartbeatHealthCheck(heartbeat, clock)
                .CheckHealthAsync(new HealthCheckContext())).Status);

        Assert.Equal(
            HealthStatus.Degraded,
            (await new FirstDoseSweepHeartbeatHealthCheck(heartbeat, clock)
                .CheckHealthAsync(new HealthCheckContext())).Status);

        Assert.Equal(
            HealthStatus.Degraded,
            (await new StockExpiryHeartbeatHealthCheck(heartbeat, clock)
                .CheckHealthAsync(new HealthCheckContext())).Status);
    }

    [Fact]
    public void TheThreeSweepsUseThreeDistinctHeartbeatKeys()
    {
        string[] keys =
        [
            ReservationExpiryHeartbeatHealthCheck.JobName,
            FirstDoseSweepHeartbeatHealthCheck.JobName,
            StockExpiryHeartbeatHealthCheck.JobName,
            WorkflowEmailHeartbeatHealthCheck.JobName,
            WorkflowTimerHeartbeatHealthCheck.JobName
        ];

        // Including the two that already existed: the heartbeat store is one dictionary for the whole process,
        // so a name collision with an older poller would be silent in both directions.
        Assert.Equal(keys.Length, keys.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public async Task TheStockSweepIsJudgedInHours_NotInTheOtherTwosMinutes()
    {
        // Worth asserting rather than trusting: expiry is measured in days, so this sweep is hourly. A check
        // that demanded a pass every five minutes here would be permanently unhealthy, and the usual response
        // to a check that is always red is to stop looking at it.
        var clock = new MutableDateTimeProvider(Now);
        var heartbeat = new WorkflowHeartbeat(clock);

        heartbeat.RecordSuccess(StockExpiryHeartbeatHealthCheck.JobName);
        clock.UtcNow = clock.UtcNow.Add(TimeSpan.FromMinutes(30));

        var result = await new StockExpiryHeartbeatHealthCheck(heartbeat, clock)
            .CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.Equal(TimeSpan.FromHours(1), StockExpiryHeartbeatHealthCheck.Interval);
    }
}
