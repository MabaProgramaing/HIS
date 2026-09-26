using GreenLand.Application.Common.HealthChecks;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Integration;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;

namespace GreenLand.Application.Tests.Features.Inventory.Integration;

/// <summary>
/// A message that cannot succeed stops being retried, becomes visible as a dead letter, and turns the
/// health check Unhealthy instead of accumulating quietly (HIS-155).
///
/// <para>
/// <b>What was wrong.</b> <c>OutboxMessage.MarkFailed</c> incremented the attempt count and nothing
/// else — no budget, no backoff, no terminal state. A poison row was retried <b>forever</b>. The failure
/// mode was never "charges are lost"; it was <b>blockage and backlog</b>: a row spinning in its own loop
/// with nothing to lift it out and no signal that anything was wrong.
/// </para>
///
/// <para>
/// <b>Why the threshold matters here.</b> This outbox is not only notifications.
/// <c>DispenseLineChargedDomainEvent</c> and the reversal/return credits each have exactly one consumer,
/// an outbox handler, and there is no patient-billing module to fall back on. A stuck <b>charge</b> is
/// unbilled revenue found at a month-end reconciliation; a stuck <b>credit</b> is <b>a patient billed
/// for a drug they handed back</b>, found by the patient.
/// </para>
///
/// <para>
/// <b>Why these run on PostgreSQL.</b> The dispatcher filters <c>NextAttemptAt</c> SQL-side, and the
/// SQLite provider the rest of this suite uses <b>cannot translate a <c>DateTimeOffset</c>
/// comparison</b> — it throws outright. HIS-147 found that bending a production query to suit the test
/// provider had already produced two user-facing defects, so the query stays correct and the tests move
/// here instead. The two tests this class replaces lived in <c>OutboxAndInboxTests</c> on SQLite; their
/// intent is preserved below.
/// </para>
/// </summary>
public class OutboxDeadLetteringTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero));

    private OutboxDispatcher Dispatcher(IPublisher publisher) =>
        new(_fixture.DbContext, publisher, _clock, NullLogger<OutboxDispatcher>.Instance);

    private async Task<OutboxMessage> StagePendingAsync()
    {
        var message = OutboxMessage.Create(
            Guid.CreateVersion7(), "Pharmacy.Dispense.LineCharged.v1", 1, "DispenseLine", Guid.CreateVersion7(),
            Guid.CreateVersion7(), "{\"lineId\":\"1\"}", _clock.UtcNow);

        _fixture.DbContext.OutboxMessages.Add(message);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        return message;
    }

    private Task<OutboxMessage> ReadRowAsync() => _fixture.DbContext.OutboxMessages.AsNoTracking().SingleAsync();

    // ---- The two tests that moved here, intent unchanged --------------------------------------------

    [RequiresPostgresFact]
    public async Task ADueRowIsRepublishedUntilItSucceeds()
    {
        var staged = await StagePendingAsync();

        // A first attempt that threw, leaving the row retriable.
        await Dispatcher(new ThrowingPublisher()).DispatchPendingAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // Past its backoff, it is picked up again and succeeds.
        _clock.UtcNow = _clock.UtcNow.AddHours(1);
        var dispatched = await Dispatcher(new NoOpPublisher()).DispatchPendingAsync();

        Assert.Equal(1, dispatched);
        var row = await ReadRowAsync();
        Assert.Equal(OutboxMessageStatus.Published, row.Status);
        Assert.Equal(2, row.AttemptCount);
        Assert.Null(row.NextAttemptAt);
        Assert.Equal(staged.EventId, row.EventId);
    }

    [RequiresPostgresFact]
    public async Task ARowIsMarkedFailedWhenTheSubscriberThrows()
    {
        await StagePendingAsync();

        var dispatched = await Dispatcher(new ThrowingPublisher()).DispatchPendingAsync();

        Assert.Equal(0, dispatched);
        var row = await ReadRowAsync();
        Assert.Equal(OutboxMessageStatus.Failed, row.Status);
        Assert.Equal("Simulated transport failure.", row.Error);
    }

    // ---- Backoff: a failed row is not retried on the next poll --------------------------------------

    [RequiresPostgresFact]
    public async Task AFailedRow_IsNotSelectedAgainUntilItsBackoffHasPassed()
    {
        // Without this, "retriable" meant "retried on every poll", which is how a poison message becomes
        // a tight loop rather than a queue entry.
        await StagePendingAsync();

        await Dispatcher(new ThrowingPublisher()).DispatchPendingAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var failedRow = await ReadRowAsync();
        Assert.Equal(1, failedRow.AttemptCount);
        Assert.NotNull(failedRow.NextAttemptAt);
        Assert.True(failedRow.NextAttemptAt > _clock.UtcNow);

        // Same instant, second poll: the row must be skipped, so the attempt count does not move.
        await Dispatcher(new ThrowingPublisher()).DispatchPendingAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(1, (await ReadRowAsync()).AttemptCount);
    }

    // ---- The budget: a permanently failing row stops --------------------------------------------------

    [RequiresPostgresFact]
    public async Task ARowThatKeepsFailing_IsDeadLetteredAndStopsBeingSelected()
    {
        await StagePendingAsync();

        // Five attempts, each past the previous backoff. The fifth spends the budget.
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await Dispatcher(new ThrowingPublisher()).DispatchPendingAsync();
            _fixture.DbContext.ChangeTracker.Clear();
            _clock.UtcNow = _clock.UtcNow.AddDays(1);
        }

        var row = await ReadRowAsync();
        Assert.Equal(OutboxMessageStatus.DeadLettered, row.Status);
        Assert.Equal(5, row.AttemptCount);

        // NextAttemptAt is cleared, so no "due" query can ever select it again -- getting it out is a
        // person's decision, not a timer's.
        Assert.Null(row.NextAttemptAt);

        // And prove it: another poll, arbitrarily far in the future, must not touch it.
        _clock.UtcNow = _clock.UtcNow.AddYears(1);
        await Dispatcher(new ThrowingPublisher()).DispatchPendingAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var untouched = await ReadRowAsync();
        Assert.Equal(5, untouched.AttemptCount);
        Assert.Equal(OutboxMessageStatus.DeadLettered, untouched.Status);
    }

    // ---- The health check ---------------------------------------------------------------------------

    [RequiresPostgresFact]
    public async Task TheHealthCheck_IsDegradedForAnOrdinaryRetry_AndUnhealthyForADeadLetter()
    {
        var check = new OutboxHealthCheck(_fixture.DbContext);
        var context = new HealthCheckContext();

        Assert.Equal(HealthStatus.Healthy, (await check.CheckHealthAsync(context)).Status);

        await StagePendingAsync();
        await Dispatcher(new ThrowingPublisher()).DispatchPendingAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        // One ordinary failure: attention, not an outage -- it will be retried.
        var degraded = await check.CheckHealthAsync(context);
        Assert.Equal(HealthStatus.Degraded, degraded.Status);

        for (var attempt = 0; attempt < 4; attempt++)
        {
            _clock.UtcNow = _clock.UtcNow.AddDays(1);
            await Dispatcher(new ThrowingPublisher()).DispatchPendingAsync();
            _fixture.DbContext.ChangeTracker.Clear();
        }

        // Budget spent: the "it will be retried" justification for Degraded is now false.
        var unhealthy = await check.CheckHealthAsync(context);
        Assert.Equal(HealthStatus.Unhealthy, unhealthy.Status);
        Assert.Equal(1, Assert.IsType<int>(unhealthy.Data["deadLettered"]));
        Assert.Contains("financial exception", unhealthy.Description);
    }

    // ---- The two conventions agree (the acceptance asks for this, and it needs no database) ---------

    [Fact]
    public void TheOutboxAndTheNotificationDelivery_UseTheSameBudgetAndTheSameCurve()
    {
        // The task said to port the sibling rather than design one, because two retry conventions in a
        // codebase are two conventions to drift apart. This asserts the observable consequence rather
        // than reading both private constants: drive each through the same failures and compare what
        // they do at every step.
        var start = new DateTimeOffset(2026, 6, 1, 9, 0, 0, TimeSpan.Zero);

        var outbox = OutboxMessage.Create(
            Guid.CreateVersion7(), "Test.Event.v1", 1, "Thing", Guid.CreateVersion7(), Guid.CreateVersion7(),
            "{}", start);

        var delivery = WorkflowNotificationDelivery.Create(
            Guid.CreateVersion7(), WorkflowNotificationChannel.Email, "someone@example.test");

        for (var attempt = 1; attempt <= 6; attempt++)
        {
            var outboxTerminal = outbox.Status == OutboxMessageStatus.DeadLettered;
            var deliveryTerminal = delivery.Status == WorkflowDeliveryStatus.DeadLettered;

            Assert.Equal(deliveryTerminal, outboxTerminal);

            if (outboxTerminal)
                break;

            outbox.MarkFailed(start, "boom");
            delivery.MarkFailedAttempt("boom", start);

            Assert.Equal(delivery.AttemptCount, outbox.AttemptCount);
            Assert.Equal(delivery.NextAttemptAt, outbox.NextAttemptAt);
            Assert.Equal(
                delivery.Status == WorkflowDeliveryStatus.DeadLettered,
                outbox.Status == OutboxMessageStatus.DeadLettered);
        }

        // Both must actually have reached the terminal state, or the loop above proved nothing.
        Assert.Equal(OutboxMessageStatus.DeadLettered, outbox.Status);
        Assert.Equal(WorkflowDeliveryStatus.DeadLettered, delivery.Status);
    }

    // ---- Harness -----------------------------------------------------------------------------------

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _fixture.DisposeAsync();

    private sealed class ThrowingPublisher : IPublisher
    {
        public Task Publish(object notification, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Simulated transport failure.");

        public Task Publish<TNotification>(TNotification notification, CancellationToken cancellationToken = default)
            where TNotification : INotification => throw new InvalidOperationException("Simulated transport failure.");
    }
}
