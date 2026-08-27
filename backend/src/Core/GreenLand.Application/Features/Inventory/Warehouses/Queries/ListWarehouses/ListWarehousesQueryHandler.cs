using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Warehouses.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Warehouses.Queries.ListWarehouses;

public sealed class ListWarehousesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWarehousesQuery, Result<IReadOnlyList<WarehouseDto>>>
{
    public async Task<Result<IReadOnlyList<WarehouseDto>>> Handle(ListWarehousesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Warehouses.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(w => w.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(w => w.Code.Contains(search) || w.Name.Contains(search));
        }

        var warehouses = await query
            .OrderBy(w => w.Name)
            .Select(w => new WarehouseDto(
                w.Id,
                w.Code,
                w.Name,
                w.ArabicName,
                w.IsActive,
                w.Type,
                w.AddressLine1,
                w.AddressLine2,
                w.City,
                w.Region,
                w.ManagerName,
                w.ManagerContact,
                w.CapacityNotes,
                w.IsDepartmentDestination,
                w.FacilityId))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<WarehouseDto>>(warehouses);
    }
}
