using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Inventory;

/// <summary>
/// Why twenty-two inventory handlers load a whole table before filtering it.
///
/// Each of them carries a comment saying DateTimeOffset comparisons do not translate on the SQLite
/// provider the test fixture uses. That is an expensive workaround -- <c>GET
/// /inventory/analytics/kpis</c> reads every row of InventoryTransactions on every call -- and it is
/// justified only as long as the claim is true, so the claim is pinned here rather than left in
/// prose.
///
/// If one of these starts failing, EF Core has gained the translation and the workarounds can go:
/// push the filters back into the WHERE clause and delete the in-memory pass.
/// </summary>
public class SqliteDateTimeOffsetProbeTests : IDisposable
{
    private readonly SqliteInMemoryFixture _fixture = new();

    public SqliteDateTimeOffsetProbeTests()
    {
        var category = ItemCategory.Create("CAT1", "Category 1");
        var uom = UnitOfMeasure.Create("EA", "Each");
        var warehouse = Warehouse.Create("WH1", "Warehouse One");
        var item = Item.Create("ITEM1", "Item One", category.Id, uom.Id);

        _fixture.DbContext.ItemCategories.Add(category);
        _fixture.DbContext.UnitsOfMeasure.Add(uom);
        _fixture.DbContext.Warehouses.Add(warehouse);
        _fixture.DbContext.Items.Add(item);
        _fixture.DbContext.SaveChanges();

        var transaction = InventoryTransaction.Create(
            InventoryTransactionType.Issue, item.Id, warehouse.Id, 1m);

        _fixture.DbContext.InventoryTransactions.Add(transaction);
        _fixture.DbContext.SaveChanges();
        _fixture.DbContext.ChangeTracker.Clear();
    }

    [Fact]
    public void SqliteCannotFilterOnDateTimeOffset()
    {
        var cutoff = new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);

        // The shape all twenty-two handlers avoid.
        var query = _fixture.DbContext.InventoryTransactions
            .AsNoTracking()
            .Where(t => t.CreatedAt >= cutoff);

        var ex = Assert.Throws<InvalidOperationException>(() => query.Count());

        Assert.Contains("could not be translated", ex.Message);
    }

    [Fact]
    public void SqliteCannotOrderByDateTimeOffset()
    {
        // This one is why GetIssuesListQueryHandler has no server-side Take: you cannot page what
        // you cannot order.
        var query = _fixture.DbContext.InventoryTransactions
            .AsNoTracking()
            .OrderByDescending(t => t.CreatedAt)
            .Take(2);

        var ex = Assert.Throws<NotSupportedException>(() => query.ToList());

        Assert.Contains("ORDER BY", ex.Message);
    }

    public void Dispose() => _fixture.Dispose();
}
