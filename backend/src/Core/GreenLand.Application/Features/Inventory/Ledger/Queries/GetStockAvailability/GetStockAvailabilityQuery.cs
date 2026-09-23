using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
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
    : IQuery<Result<StockAvailabilityDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:ledger:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}

public sealed record StockAvailabilityDto(
    Guid ItemId, Guid WarehouseId, decimal OnHand, decimal Reserved, decimal Unavailable, decimal Available);

public sealed class GetStockAvailabilityQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetStockAvailabilityQuery, Result<StockAvailabilityDto>>
{
    public async Task<Result<StockAvailabilityDto>> Handle(GetStockAvailabilityQuery request, CancellationToken cancellationToken)
    {
        if (!await FacilityScope.ContainsWarehouseAsync(dbContext, request.FacilityId, request.WarehouseId, cancellationToken))
            return Result.Failure<StockAvailabilityDto>(Error.NotFound("Warehouse.NotFound", $"Warehouse '{request.WarehouseId}' was not found."));

        // Three conditional sums in one query; "unavailable" is every status but the two usable ones,
        // spelled out so it translates (the IsUnavailable() helper is a method call, which would not).
        var totals = await dbContext.StockBalances.AsNoTracking()
            .Where(b => b.ItemId == request.ItemId && b.WarehouseId == request.WarehouseId)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                OnHand = g.Sum(b => b.QuantityOnHand),
                Reserved = g.Sum(b => b.StockStatus == StockStatus.Reserved ? b.QuantityOnHand : 0m),
                Unavailable = g.Sum(b => b.StockStatus != StockStatus.Available && b.StockStatus != StockStatus.Reserved ? b.QuantityOnHand : 0m),
            })
            .FirstOrDefaultAsync(cancellationToken);

        var onHand = totals?.OnHand ?? 0m;
        var reserved = totals?.Reserved ?? 0m;
        var unavailable = totals?.Unavailable ?? 0m;

        return Result.Success(new StockAvailabilityDto(
            request.ItemId, request.WarehouseId, onHand, reserved, unavailable, onHand - reserved - unavailable));
    }
}
