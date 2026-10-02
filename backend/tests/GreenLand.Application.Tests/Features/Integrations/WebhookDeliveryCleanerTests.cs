using GreenLand.Application.Features.Integrations.Webhooks;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Integrations;

/// <summary>
/// Spec §98: a delivery's history is pruned once it is old enough that nobody would still be looking at it -- sooner
/// for a success (kept only as proof it was sent), later for a failure (kept longer, since that is exactly the case
/// someone comes back to investigate or retry). A delivery still waiting for a retry is never touched, however old.
/// </summary>
public class WebhookDeliveryCleanerTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 9, 22, 12, 0, 0, TimeSpan.Zero);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(Now);

    public WebhookDeliveryCleanerTests()
    {
        _fixture.DbContext.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF");
    }

    public void Dispose() => _fixture.Dispose();

    private WebhookDeliveryCleaner Cleaner() => new(_fixture.DbContext, _clock);

    private WebhookDelivery Delivered(DateTimeOffset deliveredAt)
    {
        var delivery = WebhookDelivery.Queue(Guid.NewGuid(), Guid.NewGuid(), "billing.sales-invoice.posted", "{}", deliveredAt);
        delivery.RecordSuccess(200, deliveredAt);
        return delivery;
    }

    private WebhookDelivery Failed(DateTimeOffset lastAttemptAt)
    {
        var delivery = WebhookDelivery.Queue(Guid.NewGuid(), Guid.NewGuid(), "billing.sales-invoice.posted", "{}", lastAttemptAt);

        for (var i = 0; i < WebhookDelivery.MaxAttempts; i++)
            delivery.RecordFailure(500, "HTTP 500", lastAttemptAt);

        return delivery;
    }

    private WebhookDelivery Pending(DateTimeOffset queuedAt) =>
        WebhookDelivery.Queue(Guid.NewGuid(), Guid.NewGuid(), "billing.sales-invoice.posted", "{}", queuedAt);

    private async Task<List<WebhookDelivery>> RemainingAsync() => await _fixture.DbContext.WebhookDeliveries.AsNoTracking().ToListAsync();

    [Fact]
    public async Task ADeliveredRecord_IsKeptUntilItsRetentionPasses_ThenRemoved()
    {
        var justInside = Delivered(Now - WebhookDeliveryCleaner.DeliveredRetention + TimeSpan.FromMinutes(1));
        var justOutside = Delivered(Now - WebhookDeliveryCleaner.DeliveredRetention - TimeSpan.FromMinutes(1));
        _fixture.DbContext.WebhookDeliveries.AddRange(justInside, justOutside);
        await _fixture.DbContext.SaveChangesAsync();

        var result = await Cleaner().RunAsync();

        Assert.Equal(1, result.Deleted);
        Assert.Equal([justInside.Id], (await RemainingAsync()).Select(d => d.Id).ToArray());
    }

    [Fact]
    public async Task AFailedRecord_IsKeptLonger_ThanADeliveredOne()
    {
        // Old enough that a Delivered record would already be gone, but well within a Failed one's longer retention.
        var age = WebhookDeliveryCleaner.DeliveredRetention + TimeSpan.FromDays(1);
        var delivered = Delivered(Now - age);
        var failed = Failed(Now - age);
        _fixture.DbContext.WebhookDeliveries.AddRange(delivered, failed);
        await _fixture.DbContext.SaveChangesAsync();

        var result = await Cleaner().RunAsync();

        Assert.Equal(1, result.Deleted);
        Assert.Equal([failed.Id], (await RemainingAsync()).Select(d => d.Id).ToArray());
    }

    [Fact]
    public async Task APendingRecord_IsNeverRemoved_HoweverOld()
    {
        var pending = Pending(Now - TimeSpan.FromDays(3650));
        _fixture.DbContext.WebhookDeliveries.Add(pending);
        await _fixture.DbContext.SaveChangesAsync();

        var result = await Cleaner().RunAsync();

        Assert.Equal(0, result.Deleted);
        Assert.Equal([pending.Id], (await RemainingAsync()).Select(d => d.Id).ToArray());
    }

    [Fact]
    public async Task WithNothingDue_NothingHappens()
    {
        _fixture.DbContext.WebhookDeliveries.Add(Delivered(Now));
        await _fixture.DbContext.SaveChangesAsync();

        var result = await Cleaner().RunAsync();

        Assert.Equal(0, result.Deleted);
        Assert.Single(await RemainingAsync());
    }

    [Fact]
    public async Task ARemovedRecord_NoLongerAppearsInAnyQuery_ThoughItIsASoftDelete()
    {
        var delivery = Delivered(Now - WebhookDeliveryCleaner.DeliveredRetention - TimeSpan.FromDays(1));
        _fixture.DbContext.WebhookDeliveries.Add(delivery);
        await _fixture.DbContext.SaveChangesAsync();

        await Cleaner().RunAsync();

        Assert.Empty(await RemainingAsync());
        // The global soft-delete convention: the row still exists underneath the query filter.
        Assert.Equal(1, await _fixture.DbContext.WebhookDeliveries.IgnoreQueryFilters().CountAsync(d => d.Id == delivery.Id));
    }

    [Fact]
    public async Task ManyOldRecords_AreAllRemoved_AcrossSeveralBatches()
    {
        var old = Enumerable.Range(0, 30).Select(_ => Delivered(Now - WebhookDeliveryCleaner.DeliveredRetention - TimeSpan.FromDays(1))).ToList();
        _fixture.DbContext.WebhookDeliveries.AddRange(old);
        await _fixture.DbContext.SaveChangesAsync();

        var result = await Cleaner().RunAsync();

        Assert.Equal(30, result.Deleted);
        Assert.Empty(await RemainingAsync());
    }

    [Fact]
    public async Task RunningTwice_TheSecondRunDoesNothing()
    {
        _fixture.DbContext.WebhookDeliveries.Add(Delivered(Now - WebhookDeliveryCleaner.DeliveredRetention - TimeSpan.FromDays(1)));
        await _fixture.DbContext.SaveChangesAsync();

        await Cleaner().RunAsync();
        var second = await Cleaner().RunAsync();

        Assert.Equal(0, second.Deleted);
    }
}
