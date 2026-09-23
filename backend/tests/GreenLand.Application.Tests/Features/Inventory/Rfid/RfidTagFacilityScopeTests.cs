using GreenLand.Application.Common.Behaviors;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Rfid;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Tests.Features.Inventory.Rfid;

/// <summary>
/// The tag list is scoped by where a tag was last seen -- with the one exception that matters: a
/// registered tag nobody has read yet has no site to be hidden from, and is exactly the tag a
/// storekeeper is about to bind. Postgres-backed because the list orders by a DateTimeOffset.
/// </summary>
public class RfidTagFacilityScopeTests : IAsyncLifetime
{
    private readonly PostgresFixture _fixture = new();
    private readonly FakeCurrentUserFacilityScopeResolver _scope = new();

    private readonly Guid _alpha = Guid.NewGuid();
    private readonly Guid _beta = Guid.NewGuid();
    private readonly Guid _alphaStoreId;
    private readonly Guid _betaStoreId;
    private readonly Guid _itemId;

    public RfidTagFacilityScopeTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM-1", "Item", category.Id, uom.Id);
        var alphaStore = Warehouse.Create("WH-A", "Alpha store", facilityId: _alpha);
        var betaStore = Warehouse.Create("WH-B", "Beta store", facilityId: _beta);

        _fixture.DbContext.AddRange(category, uom, item, alphaStore, betaStore);
        _fixture.DbContext.SaveChanges();

        _alphaStoreId = alphaStore.Id;
        _betaStoreId = betaStore.Id;
        _itemId = item.Id;

        _fixture.DbContext.ChangeTracker.Clear();
    }

    [RequiresPostgresFact]
    public async Task Tags_AreScopedByLastSeenWarehouse_AndUnseenTagsStayVisible()
    {
        var at = DateTimeOffset.UtcNow;
        var seenInAlpha = RfidTag.Create("E20000000000000000000001", at, _itemId);
        var seenInBeta = RfidTag.Create("E20000000000000000000002", at, _itemId);
        var neverSeen = RfidTag.Create("E20000000000000000000003", at, _itemId);
        seenInAlpha.Seen(at, _alphaStoreId, null);
        seenInBeta.Seen(at, _betaStoreId, null);
        _fixture.DbContext.AddRange(seenInAlpha, seenInBeta, neverSeen);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        _scope.RestrictedFacilityId = _alpha;
        var query = new ListRfidTagsQuery();
        var behavior = new FacilityScopeBehavior<ListRfidTagsQuery, Result<IReadOnlyList<RfidTagDto>>>(_scope);
        var handler = new ListRfidTagsQueryHandler(_fixture.DbContext);
        var result = await behavior.Handle(query, ct => handler.Handle(query, ct), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var epcs = result.Value.Select(t => t.Epc).ToList();
        Assert.Contains(seenInAlpha.Epc, epcs);
        Assert.Contains(neverSeen.Epc, epcs);
        Assert.DoesNotContain(seenInBeta.Epc, epcs);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync() => _fixture.DisposeAsync().AsTask();
}
