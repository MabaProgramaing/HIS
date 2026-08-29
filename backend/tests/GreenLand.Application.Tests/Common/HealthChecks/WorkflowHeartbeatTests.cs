using GreenLand.Application.Common.HealthChecks;
using GreenLand.Application.Tests.TestDoubles;

namespace GreenLand.Application.Tests.Common.HealthChecks;

public sealed class WorkflowHeartbeatTests
{
    [Fact]
    public void GetLastSuccessUtc_BeforeAnyRecord_ReturnsNull()
    {
        var heartbeat = new WorkflowHeartbeat(new FakeDateTimeProvider());

        Assert.Null(heartbeat.GetLastSuccessUtc("some-job"));
    }

    [Fact]
    public void RecordSuccess_ThenGetLastSuccessUtc_ReturnsTheRecordedTime()
    {
        var clock = new MutableDateTimeProvider(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero));
        var heartbeat = new WorkflowHeartbeat(clock);

        heartbeat.RecordSuccess("job-a");

        Assert.Equal(clock.UtcNow, heartbeat.GetLastSuccessUtc("job-a"));
    }

    [Fact]
    public void RecordSuccess_TracksEachJobNameIndependently()
    {
        var clock = new MutableDateTimeProvider(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero));
        var heartbeat = new WorkflowHeartbeat(clock);

        heartbeat.RecordSuccess("job-a");
        clock.UtcNow = clock.UtcNow.AddMinutes(5);
        heartbeat.RecordSuccess("job-b");

        Assert.NotEqual(heartbeat.GetLastSuccessUtc("job-a"), heartbeat.GetLastSuccessUtc("job-b"));
        Assert.Null(heartbeat.GetLastSuccessUtc("job-c"));
    }
}
