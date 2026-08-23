using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.WarehouseLocations.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.WarehouseLocations.Queries.ListWarehouseLocations;

public sealed class ListWarehouseLocationsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWarehouseLocationsQuery, Result<IReadOnlyList<WarehouseLocationDto>>>
{
    public async Task<Result<IReadOnlyList<WarehouseLocationDto>>> Handle(ListWarehouseLocationsQuery request, CancellationToken cancellationToken)
    {
        var locations = await dbContext.WarehouseLocations
            .AsNoTracking()
            .Where(l => l.WarehouseId == request.WarehouseId && l.IsActive)
            .OrderBy(l => l.Name)
            .Select(l => new WarehouseLocationDto(l.Id, l.WarehouseId, l.Code, l.Name, l.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<WarehouseLocationDto>>(locations);
    }
}
