using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.StockLots;

public sealed record StockLotDto(
    Guid Id,
    Guid ItemId,
    string ItemCode,
    string LotNumber,
    DateOnly? ExpiryDate,
    DateOnly? ManufacturingDate,
    Guid? ManufacturerId,
    string? CountryOfOrigin,
    Guid? SupplierId,
    bool IsRecallBlocked,
    decimal QuantityOnHand);

public sealed record StockSerialDto(
    Guid Id,
    Guid ItemId,
    string SerialNumber,
    Guid? StockLotId,
    string Status,
    Guid? CurrentWarehouseId,
    Guid? CurrentLocationId);

// ---- List lots for an item -------------------------------------------------------------------

public sealed record ListItemStockLotsQuery(Guid ItemId, bool IncludeEmpty = false)
    : IQuery<Result<IReadOnlyList<StockLotDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:stock-lots:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListItemStockLotsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListItemStockLotsQuery, Result<IReadOnlyList<StockLotDto>>>
{
    public async Task<Result<IReadOnlyList<StockLotDto>>> Handle(ListItemStockLotsQuery request, CancellationToken cancellationToken)
    {
        var itemCode = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == request.ItemId).Select(i => i.Code).FirstOrDefaultAsync(cancellationToken);

        if (itemCode is null)
            return Result.Failure<IReadOnlyList<StockLotDto>>(Error.NotFound("Item.NotFound", "The specified item was not found."));

        var lots = await dbContext.StockLots.AsNoTracking()
            .Where(l => l.ItemId == request.ItemId)
            .Select(l => new
            {
                l.Id, l.ItemId, l.LotNumber, l.ExpiryDate, l.ManufacturingDate,
                l.ManufacturerId, l.CountryOfOrigin, l.SupplierId, l.IsRecallBlocked,
            })
            .ToListAsync(cancellationToken);

        if (lots.Count == 0)
            return Result.Success<IReadOnlyList<StockLotDto>>([]);

        var lotIds = lots.Select(l => l.Id).ToList();

        // Balance per lot as one grouped SUM(CASE ...) in the database: a lot that has moved ten
        // thousand times is one row back, not ten thousand. The membership test against
        // InboundTypes is what makes the sign translatable; a call to IsInbound would not be.
        var balanceByLot = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.StockLotId != null && lotIds.Contains(t.StockLotId.Value))
            .InFacility(dbContext, request.FacilityId, t => t.WarehouseId)
            .GroupBy(t => t.StockLotId!.Value)
            .Select(g => new
            {
                StockLotId = g.Key,
                QuantityOnHand = g.Sum(t => InventoryTransaction.InboundTypes.Contains(t.Type) ? t.Quantity : -t.Quantity),
            })
            .ToDictionaryAsync(g => g.StockLotId, g => g.QuantityOnHand, cancellationToken);

        var dtos = lots
            .Select(l => new StockLotDto(
                l.Id, l.ItemId, itemCode, l.LotNumber, l.ExpiryDate, l.ManufacturingDate,
                l.ManufacturerId, l.CountryOfOrigin, l.SupplierId, l.IsRecallBlocked,
                balanceByLot.GetValueOrDefault(l.Id)))
            .Where(d => request.IncludeEmpty || d.QuantityOnHand != 0)
            .OrderBy(d => d.ExpiryDate ?? DateOnly.MaxValue).ThenBy(d => d.LotNumber)
            .ToList();

        return Result.Success<IReadOnlyList<StockLotDto>>(dtos);
    }
}

// ---- List serials for an item ---------------------------------------------------------------

public sealed record ListItemStockSerialsQuery(Guid ItemId)
    : IQuery<Result<IReadOnlyList<StockSerialDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:stock-lots:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed class ListItemStockSerialsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListItemStockSerialsQuery, Result<IReadOnlyList<StockSerialDto>>>
{
    public async Task<Result<IReadOnlyList<StockSerialDto>>> Handle(ListItemStockSerialsQuery request, CancellationToken cancellationToken)
    {
        var serials = await dbContext.StockSerials.AsNoTracking()
            .Where(s => s.ItemId == request.ItemId)
            .InFacility(dbContext, request.FacilityId, s => s.CurrentWarehouseId)
            .OrderBy(s => s.SerialNumber)
            .Select(s => new StockSerialDto(
                s.Id, s.ItemId, s.SerialNumber, s.StockLotId, s.Status.ToString(), s.CurrentWarehouseId, s.CurrentLocationId))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<StockSerialDto>>(serials);
    }
}
