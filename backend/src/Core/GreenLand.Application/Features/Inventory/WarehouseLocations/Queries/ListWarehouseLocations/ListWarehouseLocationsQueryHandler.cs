using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.WarehouseLocations.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Queries.ListWarehouseLocations;

public sealed class ListWarehouseLocationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWarehouseLocationsQuery, Result<IReadOnlyList<WarehouseLocationDto>>>
{
    public async Task<Result<IReadOnlyList<WarehouseLocationDto>>> Handle(ListWarehouseLocationsQuery request, CancellationToken cancellationToken)
    {
        if (!await FacilityScope.ContainsWarehouseAsync(dbContext, request.FacilityId, request.WarehouseId, cancellationToken))
            return Result.Failure<IReadOnlyList<WarehouseLocationDto>>(Error.NotFound("Warehouse.NotFound", $"Warehouse '{request.WarehouseId}' was not found."));

        var query = dbContext.WarehouseLocations.AsNoTracking().Where(l => l.WarehouseId == request.WarehouseId);

        if (!request.IncludeInactive)
            query = query.Where(l => l.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(l => l.Code.Contains(search) || l.Name.Contains(search));
        }

        var locations = await query
            .OrderBy(l => l.Level).ThenBy(l => l.Code)
            .Select(l => new WarehouseLocationDto(
                l.Id, l.WarehouseId, l.ParentLocationId, l.Code, l.Name, l.ArabicName,
                l.LocationType.ToString(), l.Level.ToString(), l.Capacity, l.AllowedCategoryId,
                l.MinTemperatureCelsius, l.MaxTemperatureCelsius, l.SecurityClass, l.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<WarehouseLocationDto>>(locations);
    }
}
