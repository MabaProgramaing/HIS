using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Queries.GetPutawaySuggestion;

/// <summary>
/// Ranks eligible active locations in a warehouse for putting away a quantity of an item, using the
/// item's storage requirements + the location's remaining capacity (spec §8.3, optional). Purely
/// advisory — the receiver still chooses where stock goes.
/// </summary>
public sealed record GetPutawaySuggestionQuery(Guid WarehouseId, Guid ItemId, decimal Quantity)
    : IQuery<Result<IReadOnlyList<PutawaySuggestionDto>>>, IRequirePermission
{
    public string PermissionCode => "inventory:warehouse-locations:read";
}

public sealed record PutawaySuggestionDto(
    Guid LocationId,
    string Code,
    string Name,
    string LocationType,
    string Level,
    decimal? Capacity,
    decimal CurrentQuantity,
    decimal? RemainingCapacity,
    bool CategoryMatches);
