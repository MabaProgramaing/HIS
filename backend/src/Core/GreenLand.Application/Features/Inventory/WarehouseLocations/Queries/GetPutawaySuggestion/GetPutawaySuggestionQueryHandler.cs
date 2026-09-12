using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Queries.GetPutawaySuggestion;

public sealed class GetPutawaySuggestionQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetPutawaySuggestionQuery, Result<IReadOnlyList<PutawaySuggestionDto>>>
{
    public async Task<Result<IReadOnlyList<PutawaySuggestionDto>>> Handle(
        GetPutawaySuggestionQuery request, CancellationToken cancellationToken)
    {
        if (!await FacilityScope.ContainsWarehouseAsync(dbContext, request.FacilityId, request.WarehouseId, cancellationToken))
            return Result.Failure<IReadOnlyList<PutawaySuggestionDto>>(Error.NotFound("Warehouse.NotFound", $"Warehouse '{request.WarehouseId}' was not found."));

        var item = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == request.ItemId)
            .Select(i => new { i.Id, i.CategoryId })
            .FirstOrDefaultAsync(cancellationToken);

        if (item is null)
            return Result.Failure<IReadOnlyList<PutawaySuggestionDto>>(
                Error.Validation("Putaway.InvalidItem", "The specified item does not exist."));

        var locations = await dbContext.WarehouseLocations.AsNoTracking()
            .Where(l => l.WarehouseId == request.WarehouseId && l.IsActive)
            .Where(l => l.LocationType == StorageLocationType.Normal || l.LocationType == StorageLocationType.Cold
                        || l.LocationType == StorageLocationType.Controlled)
            .Select(l => new
            {
                l.Id, l.Code, l.Name, l.LocationType, l.Level, l.Capacity, l.AllowedCategoryId,
            })
            .ToListAsync(cancellationToken);

        if (locations.Count == 0)
            return Result.Success<IReadOnlyList<PutawaySuggestionDto>>([]);

        var locationIds = locations.Select(l => l.Id).ToList();

        // Current quantity per location for this item, as one grouped SUM(CASE ...) in the database
        // rather than every movement at every candidate location pulled into memory. The
        // membership test against InboundTypes is what makes the sign translatable.
        var currentByLocation = await dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.ItemId == request.ItemId && t.LocationId != null && locationIds.Contains(t.LocationId.Value))
            .GroupBy(t => t.LocationId!.Value)
            .Select(g => new
            {
                LocationId = g.Key,
                Current = g.Sum(t => InventoryTransaction.InboundTypes.Contains(t.Type) ? t.Quantity : -t.Quantity),
            })
            .ToDictionaryAsync(g => g.LocationId, g => g.Current, cancellationToken);

        var suggestions = locations
            .Select(l =>
            {
                var current = currentByLocation.GetValueOrDefault(l.Id);
                var remaining = l.Capacity.HasValue ? l.Capacity.Value - current : (decimal?)null;
                var categoryMatches = l.AllowedCategoryId is null || l.AllowedCategoryId == item.CategoryId;
                return new PutawaySuggestionDto(
                    l.Id, l.Code, l.Name, l.LocationType.ToString(), l.Level.ToString(), l.Capacity, current, remaining, categoryMatches);
            })
            // Prefer a matching category, then a location with room for the whole quantity, then most spare room.
            .Where(s => s.CategoryMatches)
            .OrderByDescending(s => s.RemainingCapacity is null || s.RemainingCapacity >= request.Quantity)
            .ThenByDescending(s => s.RemainingCapacity ?? decimal.MaxValue)
            .ThenBy(s => s.Code)
            .ToList();

        return Result.Success<IReadOnlyList<PutawaySuggestionDto>>(suggestions);
    }
}
