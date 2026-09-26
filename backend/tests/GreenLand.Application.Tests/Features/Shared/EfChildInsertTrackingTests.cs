using System.Reflection;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Shared;

/// <summary>
/// The child-insert defect, and the guard that refuses it (HIS-104).
///
/// Every entity here assigns its own Id in a factory method. Hand a new child to a parent the change
/// tracker already holds and EF reads the set key as "this row exists": the INSERT goes out as an
/// UPDATE of a row nobody wrote. HIS-079 found the first one when every kit refill was broken, and it
/// has been found and fixed one call site at a time five times since. These tests are the standing
/// answer instead of a sixth.
/// </summary>
public class EfChildInsertTrackingTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    private readonly Guid _itemId;
    private readonly Guid _supplierId;
    private readonly Guid _warehouseId;

    public EfChildInsertTrackingTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var supplier = Supplier.Create("SUP1", "Supplier One");

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.Suppliers.Add(supplier);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        _itemId = item.Id;
        _supplierId = supplier.Id;
        _warehouseId = warehouse.Id;
    }

    private Guid SeedOrder()
    {
        var order = PurchaseOrder.Create("PO-GUARD-1", _supplierId, _warehouseId);
        order.AddLine(_itemId, 5m, unitCost: 2m);

        _fixture.DbContext.PurchaseOrders.Add(order);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();

        return order.Id;
    }

    /// <summary>
    /// The deliberately broken case. Without the guard this save issues an UPDATE against a row that
    /// was never inserted: zero rows affected, and a DbUpdateConcurrencyException blaming a
    /// collision that never happened. The line is simply lost.
    /// </summary>
    [Fact]
    public async Task AChildHandedToATrackedParent_IsRefusedRatherThanUpdatingARowNobodyWrote()
    {
        var orderId = SeedOrder();

        var order = await _fixture.DbContext.PurchaseOrders
            .Include(p => p.Lines)
            .SingleAsync(p => p.Id == orderId);

        order.AddLine(_itemId, 3m, unitCost: 2m);

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _fixture.DbContext.SaveChangesAsync());

        Assert.Contains("PurchaseOrderLine", failure.Message);
        Assert.Contains("rows nothing ever read", failure.Message);
        Assert.Contains("HIS-104", failure.Message);
    }

    /// <summary>The fix, and the proof that it is a fix: the second line is actually there.</summary>
    [Fact]
    public async Task TheSameChildAddedToItsOwnSet_Inserts()
    {
        var orderId = SeedOrder();

        var order = await _fixture.DbContext.PurchaseOrders
            .Include(p => p.Lines)
            .SingleAsync(p => p.Id == orderId);

        order.AddLine(_itemId, 3m, unitCost: 2m);
        var line = order.Lines.Last();
        _fixture.DbContext.PurchaseOrderLines.Add(line);

        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        var lines = await _fixture.DbContext.PurchaseOrderLines.AsNoTracking()
            .Where(l => l.PurchaseOrderId == orderId)
            .ToListAsync();

        Assert.Equal(2, lines.Count);
        Assert.Contains(lines, l => l.Id == line.Id && l.OrderedQuantity == 3m);
    }

    /// <summary>
    /// A parent that is itself new needs no ceremony: it is Added, and EF cascades that to its whole
    /// graph. This is why the defect hides -- the create path, which every feature has a test for,
    /// is correct, and only the second visit to an existing aggregate is broken.
    /// </summary>
    [Fact]
    public async Task AChildOfAParentThatIsItselfNew_SavesWithNoExtraCall()
    {
        var order = PurchaseOrder.Create("PO-GUARD-2", _supplierId, _warehouseId);
        order.AddLine(_itemId, 5m, unitCost: 2m);
        order.AddLine(_itemId, 7m, unitCost: 2m);

        _fixture.DbContext.PurchaseOrders.Add(order);
        await _fixture.DbContext.SaveChangesAsync();
        _fixture.DbContext.ChangeTracker.Clear();

        Assert.Equal(
            2,
            await _fixture.DbContext.PurchaseOrderLines.AsNoTracking().CountAsync(l => l.PurchaseOrderId == order.Id));
    }

    /// <summary>
    /// The one pattern that looks identical and is deliberate: specifications read AsNoTracking, so
    /// GenericRepository.Update routinely attaches a detached root that this context never read. The
    /// repository names it to the guard, so it is not mistaken for a phantom child. If this ever
    /// starts throwing, the escape hatch has been bypassed -- not the guard being over-eager.
    /// </summary>
    [Fact]
    public async Task ADetachedRootTheRepositoryNames_IsNotMistakenForAChild()
    {
        var orderId = SeedOrder();

        var detached = await _fixture.DbContext.PurchaseOrders.AsNoTracking()
            .Include(p => p.Lines)
            .SingleAsync(p => p.Id == orderId);

        detached.Submit();

        _fixture.UnitOfWork.Repository<PurchaseOrder>().Update(detached);
        await _fixture.UnitOfWork.SaveChangesAsync(CancellationToken.None);
        _fixture.DbContext.ChangeTracker.Clear();

        var reloaded = await _fixture.DbContext.PurchaseOrders.AsNoTracking().SingleAsync(p => p.Id == orderId);

        Assert.Equal(PurchaseOrderStatus.Submitted, reloaded.Status);
    }

    /// <summary>
    /// The coverage half, modelled on HIS-099's concurrency-token sweep: a list of known offenders
    /// goes stale, so this asks the model instead.
    ///
    /// The only fix available at a call site is <c>dbContext.&lt;Set&gt;.Add(child)</c>, which needs
    /// the child type to be on <see cref="IApplicationDbContext"/>. A child that is only reachable
    /// through its parent's navigation cannot be fixed at all, so adding one is the thing to catch --
    /// at the moment the aggregate is written, not the morning its second visit fails in production.
    /// </summary>
    [Fact]
    public void EveryChildEntityInTheModel_CanBeAddedToItsOwnSet()
    {
        var sets = typeof(IApplicationDbContext).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>))
            .Select(p => p.PropertyType.GetGenericArguments()[0])
            .ToHashSet();

        var unfixable = _fixture.DbContext.Model.GetEntityTypes()
            // Owned types share their owner's key and are written with the owner, so they are never
            // an insert pretending to be an update, and they have no set of their own by design.
            .Where(e => !e.IsOwned())
            .Where(e => e.GetForeignKeys().Any(fk => fk.PrincipalToDependent?.IsCollection == true))
            .Select(e => e.ClrType)
            .Where(clr => !sets.Contains(clr))
            .Select(clr => clr.Name)
            .Distinct()
            .OrderBy(n => n)
            .ToList();

        Assert.True(
            unfixable.Count == 0,
            "These entities are children of a collection navigation but have no DbSet on "
            + "IApplicationDbContext, so a handler cannot state that a new one is an insert: "
            + string.Join(", ", unfixable));
    }

    public void Dispose()
    {
        _fixture.Dispose();
        GC.SuppressFinalize(this);
    }
}
