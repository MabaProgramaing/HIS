using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockAvailability;

/// <summary>
/// The 4-value availability breakdown for an item in a warehouse (spec §16.2): On Hand, Reserved,
/// Unavailable (quarantine/damaged/expired/rejected/in-transit/recall-hold), and Available
/// (= On Hand − Reserved − Unavailable). Read from the StockBalance projection for speed; a
/// consistency test proves the projection matches a full ledger replay.
/// </summary>
public sealed record GetStockAvailabilityQuery(Guid ItemId, Guid WarehouseId)
    : IQuery<Result<StockAvailabilityDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:ledger:read";
}

public sealed record StockAvailabilityDto(
    Guid ItemId, Guid WarehouseId, decimal OnHand, decimal Reserved, decimal Unavailable, decimal Available);

public sealed class GetStockAvailabilityQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetStockAvailabilityQuery, Result<StockAvailabilityDto>>
{
    public async Task<Result<StockAvailabilityDto>> Handle(GetStockAvailabilityQuery request, CancellationToken cancellationToken)
    {
        var rows = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == request.ItemId && b.WarehouseId == request.WarehouseId)
            .Select(b => new { b.StockStatus, b.QuantityOnHand })
            .ToListAsync(cancellationToken);

        var onHand = rows.Sum(r => r.QuantityOnHand);
        var reserved = rows.Where(r => r.StockStatus == StockStatus.Reserved).Sum(r => r.QuantityOnHand);
        var unavailable = rows.Where(r => r.StockStatus.IsUnavailable()).Sum(r => r.QuantityOnHand);

        return Result.Success(new StockAvailabilityDto(
            request.ItemId, request.WarehouseId, onHand, reserved, unavailable, onHand - reserved - unavailable));
    }
}
