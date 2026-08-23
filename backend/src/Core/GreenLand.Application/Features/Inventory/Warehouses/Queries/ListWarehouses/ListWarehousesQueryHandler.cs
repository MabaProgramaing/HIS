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
        var warehouses = await dbContext.Warehouses
            .AsNoTracking()
            .Where(w => w.IsActive)
            .OrderBy(w => w.Name)
            .Select(w => new WarehouseDto(w.Id, w.Code, w.Name, w.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<WarehouseDto>>(warehouses);
    }
}
