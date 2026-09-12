using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Dashboard.DTOs;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Dashboard.Queries.GetTopConsumedItems;

/// <summary>
/// Ranks items by total quantity issued over a trailing window, feeding the Phase 21 "top
/// consumed items" dashboard widget. Derived purely from the InventoryTransaction ledger, same
/// as GetItemMovementAnalysisQueryHandler -- no separate consumption/demand table.
/// </summary>
public sealed class GetTopConsumedItemsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetTopConsumedItemsQuery, Result<TopConsumedItemsReportDto>>
{
    public async Task<Result<TopConsumedItemsReportDto>> Handle(
        GetTopConsumedItemsQuery request, CancellationToken cancellationToken)
    {
        var top = request.Top is < 1 or > 100 ? 10 : request.Top;
        var monthsBack = request.MonthsBack is < 1 or > 36 ? 3 : request.MonthsBack;

        var now = DateTimeOffset.UtcNow;
        var periodStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero).AddMonths(-(monthsBack - 1));

        var query = dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.Type == InventoryTransactionType.Issue)
            .InFacility(dbContext, request.FacilityId, t => t.WarehouseId);

        if (request.WarehouseId is not null)
            query = query.Where(t => t.WarehouseId == request.WarehouseId);

        // Filtered and grouped in the database. This used to read every Issue transaction ever
        // recorded into memory before looking at the date at all, because SQLite -- which only the
        // test fixture uses -- cannot translate a DateTimeOffset comparison. The tests for this
        // handler run on Postgres for that reason; see PostgresFixture.
        var totalsByItem = await query
            .Where(t => t.CreatedAt >= periodStart)
            .GroupBy(t => t.ItemId)
            .Select(g => new { ItemId = g.Key, TotalQuantityIssued = g.Sum(t => t.Quantity) })
            .ToListAsync(cancellationToken);

        if (totalsByItem.Count == 0)
            return Result.Success(new TopConsumedItemsReportDto(monthsBack, request.WarehouseId, []));

        var itemIds = totalsByItem.Select(t => t.ItemId).ToList();

        var itemsById = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var ranked = totalsByItem
            .Where(t => itemsById.ContainsKey(t.ItemId))
            .OrderByDescending(t => t.TotalQuantityIssued)
            .ThenBy(t => itemsById[t.ItemId].Code)
            .Take(top)
            .Select((t, index) =>
            {
                var item = itemsById[t.ItemId];
                return new TopConsumedItemDto(index + 1, item.Id, item.Code, item.Name, item.ArabicName, t.TotalQuantityIssued);
            })
            .ToList();

        return Result.Success(new TopConsumedItemsReportDto(monthsBack, request.WarehouseId, ranked));
    }
}
