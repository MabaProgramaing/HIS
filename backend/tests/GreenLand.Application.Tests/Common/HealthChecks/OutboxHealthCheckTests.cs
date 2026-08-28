using GreenLand.Application.Common.HealthChecks;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Integration;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace GreenLand.Application.Tests.Common.HealthChecks;

/// <summary>
/// P2 gap-analysis finding: health checks covered only DB/Redis, with no visibility into the
/// transactional outbox backlog. Confirmed via grep to be the first custom <see cref="IHealthCheck"/>
/// this codebase has, so there was nothing to extend -- this is also its first test coverage.
/// </summary>
public sealed class OutboxHealthCheckTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private static OutboxMessage CreateMessage(OutboxMessageStatus status)
    {
        var message = OutboxMessage.Create(
            Guid.CreateVersion7(), "Test.Event.v1", 1, "TestAggregate", Guid.CreateVersion7(),
            Guid.CreateVersion7(), "{}", DateTimeOffset.UtcNow);

        if (status == OutboxMessageStatus.Failed)
            message.MarkFailed(DateTimeOffset.UtcNow, "boom");
        else if (status == OutboxMessageStatus.Published)
            message.MarkPublished(DateTimeOffset.UtcNow);

        return message;
    }

    [Fact]
    public async Task CheckHealthAsync_NoFailedMessages_ReportsHealthy()
    {
        _fixture.DbContext.OutboxMessages.AddRange(CreateMessage(OutboxMessageStatus.Published), CreateMessage(OutboxMessageStatus.Pending));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new OutboxHealthCheck(_fixture.DbContext).CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, result.Status);
        Assert.Equal(1, result.Data["pending"]);
        Assert.Equal(0, result.Data["failed"]);
    }

    [Fact]
    public async Task CheckHealthAsync_SomeFailedMessages_ReportsDegradedWithCounts()
    {
        _fixture.DbContext.OutboxMessages.AddRange(
            CreateMessage(OutboxMessageStatus.Failed), CreateMessage(OutboxMessageStatus.Failed), CreateMessage(OutboxMessageStatus.Published));
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var result = await new OutboxHealthCheck(_fixture.DbContext).CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Degraded, result.Status);
        Assert.Equal(2, result.Data["failed"]);
        Assert.Contains("2 outbox message", result.Description);
    }

    public void Dispose() => _fixture.Dispose();
}
