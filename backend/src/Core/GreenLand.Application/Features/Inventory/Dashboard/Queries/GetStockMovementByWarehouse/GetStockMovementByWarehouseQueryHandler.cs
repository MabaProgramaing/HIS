using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Dashboard.DTOs;
using GreenLand.Domain.Entities.Inventory;
using Microsoft.EntityFrameworkCore;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Dashboard.Queries.GetStockMovementByWarehouse;

/// <summary>
/// Reports total inbound (Receipt/PositiveAdjustment/TransferIn/OpeningBalance) and outbound
/// (Issue/NegativeAdjustment/TransferOut) quantity per warehouse over a trailing window, feeding
/// the Phase 21 stock movement widget. Derived from the ledger only, same source of truth as
/// every other inventory report -- no stored aggregate.
/// </summary>
public sealed class GetStockMovementByWarehouseQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetStockMovementByWarehouseQuery, Result<StockMovementByWarehouseReportDto>>
{
    public async Task<Result<StockMovementByWarehouseReportDto>> Handle(
        GetStockMovementByWarehouseQuery request, CancellationToken cancellationToken)
    {
        var monthsBack = request.MonthsBack is < 1 or > 36 ? 3 : request.MonthsBack;

        var now = DateTimeOffset.UtcNow;
        var periodStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero).AddMonths(-(monthsBack - 1));

        var warehouses = await dbContext.Warehouses.AsNoTracking()
            .Where(w => w.IsActive)
            .Select(w => new { w.Id, w.Code, w.Name, w.ArabicName })
            .ToListAsync(cancellationToken);

        if (warehouses.Count == 0)
            return Result.Success(new StockMovementByWarehouseReportDto(monthsBack, []));

        var warehouseIds = warehouses.Select(w => w.Id).ToList();

        // Filtered and aggregated in the database: one row per warehouse, rather than every
        // transaction in every active warehouse pulled into memory to be dated afterwards. SQLite --
        // which only the test fixture uses -- can translate neither the DateTimeOffset comparison
        // nor a call to IsInbound, hence the array membership test and the Postgres-backed tests.
        var movementsByWarehouse = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => warehouseIds.Contains(t.WarehouseId) && t.CreatedAt >= periodStart)
            .GroupBy(t => t.WarehouseId)
            .Select(g => new
            {
                WarehouseId = g.Key,
                TotalInboundQuantity = g
                    .Where(t => InventoryTransaction.InboundTypes.Contains(t.Type))
                    .Sum(t => t.Quantity),
                TotalOutboundQuantity = g
                    .Where(t => !InventoryTransaction.InboundTypes.Contains(t.Type))
                    .Sum(t => t.Quantity),
            })
            .ToDictionaryAsync(g => g.WarehouseId, cancellationToken);

        var result = warehouses
            .Select(w =>
            {
                var movement = movementsByWarehouse.GetValueOrDefault(w.Id);
                var totalIn = movement?.TotalInboundQuantity ?? 0m;
                var totalOut = movement?.TotalOutboundQuantity ?? 0m;

                return new WarehouseStockMovementDto(w.Id, w.Code, w.Name, w.ArabicName, totalIn, totalOut, totalIn - totalOut);
            })
            .OrderByDescending(w => w.TotalInboundQuantity + w.TotalOutboundQuantity)
            .ToList();

        return Result.Success(new StockMovementByWarehouseReportDto(monthsBack, result));
    }
}
