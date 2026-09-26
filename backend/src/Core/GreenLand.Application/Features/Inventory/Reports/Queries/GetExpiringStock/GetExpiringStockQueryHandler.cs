using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Reports.DTOs;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Reports.Queries.GetExpiringStock;

/// <summary>
/// Reports lots whose ExpiryDate falls within the requested window and still have positive on-hand
/// stock. Lot number is capture-and-report only this phase -- no FEFO allocation happens on Issue
/// transactions, so an outbound movement is never attributed back to the specific lot it drew down.
/// That means a lot's own ledger rows can only ever sum to its as-received quantity; to still exclude
/// lots that are fully used up, each lot's reported quantity is the lesser of its received quantity
/// and the item+warehouse's overall on-hand balance (so total reported expiring stock can never
/// overstate what GetStockBalance says is actually on hand), and a lot is dropped once no on-hand
/// balance remains to attribute to it.
///
/// Two grouped queries, both filtered in the database: the receipts of lots expiring inside the
/// window, and the on-hand balance of only the scopes those lots belong to. This used to load the
/// whole ledger (every row of every warehouse) and do both sums here.
/// </summary>
public sealed class GetExpiringStockQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetExpiringStockQuery, Result<ExpiringStockReportDto>>
{
    public async Task<Result<ExpiringStockReportDto>> Handle(GetExpiringStockQuery request, CancellationToken cancellationToken)
    {
        var withinDays = request.WithinDays <= 0 ? 90 : request.WithinDays;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var cutoff = today.AddDays(withinDays);

        var transactionsQuery = dbContext.InventoryTransactions.AsNoTracking()
            .InFacility(dbContext, request.FacilityId, t => t.WarehouseId);

        if (request.WarehouseId is not null)
            transactionsQuery = transactionsQuery.Where(t => t.WarehouseId == request.WarehouseId);

        var receivedByLot = await transactionsQuery
            .Where(t => t.ExpiryDate != null && t.ExpiryDate <= cutoff && InventoryTransaction.InboundTypes.Contains(t.Type))
            .GroupBy(t => new { t.ItemId, t.WarehouseId, t.LotNumber, ExpiryDate = t.ExpiryDate!.Value })
            .Select(g => new
            {
                g.Key.ItemId,
                g.Key.WarehouseId,
                g.Key.LotNumber,
                g.Key.ExpiryDate,
                ReceivedQuantity = g.Sum(t => t.Quantity),
            })
            .ToListAsync(cancellationToken);

        if (receivedByLot.Count == 0)
            return Result.Success(new ExpiringStockReportDto(0, []));

        var itemIds = receivedByLot.Select(l => l.ItemId).Distinct().ToList();

        // Overall on-hand balance per (item, warehouse), the same rule GetStockBalance uses -- caps
        // how much of each lot's received quantity can still be considered genuinely on hand.
        var balanceByScope = await transactionsQuery
            .Where(t => itemIds.Contains(t.ItemId))
            .GroupBy(t => new { t.ItemId, t.WarehouseId })
            .Select(g => new
            {
                g.Key.ItemId,
                g.Key.WarehouseId,
                QuantityOnHand = g.Sum(t => InventoryTransaction.InboundTypes.Contains(t.Type) ? t.Quantity : -t.Quantity),
            })
            .ToDictionaryAsync(b => (b.ItemId, b.WarehouseId), b => b.QuantityOnHand, cancellationToken);

        var expiringLots = receivedByLot
            .Select(l => new
            {
                l.ItemId,
                l.WarehouseId,
                l.LotNumber,
                l.ExpiryDate,
                QuantityOnHand = Math.Min(l.ReceivedQuantity, balanceByScope.GetValueOrDefault((l.ItemId, l.WarehouseId))),
            })
            .Where(b => b.QuantityOnHand > 0)
            .ToList();

        if (expiringLots.Count == 0)
            return Result.Success(new ExpiringStockReportDto(0, []));

        var warehouseIds = expiringLots.Select(l => l.WarehouseId).Distinct().ToList();

        var itemsById = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.Code, i.Name, i.ArabicName })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        var warehousesById = await dbContext.Warehouses.AsNoTracking()
            .Where(w => warehouseIds.Contains(w.Id))
            .Select(w => new { w.Id, w.Code, w.Name, w.ArabicName })
            .ToDictionaryAsync(w => w.Id, cancellationToken);

        var lines = expiringLots
            .Where(l => itemsById.ContainsKey(l.ItemId) && warehousesById.ContainsKey(l.WarehouseId))
            .Select(l =>
            {
                var item = itemsById[l.ItemId];
                var warehouse = warehousesById[l.WarehouseId];

                return new ExpiringStockLineDto(
                    item.Id,
                    item.Code,
                    item.Name,
                    item.ArabicName,
                    warehouse.Id,
                    warehouse.Code,
                    warehouse.Name,
                    warehouse.ArabicName,
                    l.LotNumber,
                    l.ExpiryDate,
                    l.ExpiryDate.DayNumber - today.DayNumber,
                    l.QuantityOnHand);
            });

        // The search narrows the report's own rows, already reduced to the expiring lots; it is not
        // a table scan, and keeping it here keeps it case-insensitive on every provider.
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            lines = lines.Where(l =>
                l.ItemCode.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                l.ItemName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (l.LotNumber != null && l.LotNumber.Contains(search, StringComparison.OrdinalIgnoreCase)));
        }

        var result = lines
            .OrderBy(l => l.ExpiryDate)
            .ThenBy(l => l.ItemCode)
            .ToList();

        return Result.Success(new ExpiringStockReportDto(result.Count, result));
    }
}
