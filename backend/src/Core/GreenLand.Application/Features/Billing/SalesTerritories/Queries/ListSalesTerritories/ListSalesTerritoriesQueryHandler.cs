using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesTerritories.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.SalesTerritories.Queries.ListSalesTerritories;

public sealed class ListSalesTerritoriesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListSalesTerritoriesQuery, Result<IReadOnlyList<SalesTerritoryDto>>>
{
    public async Task<Result<IReadOnlyList<SalesTerritoryDto>>> Handle(ListSalesTerritoriesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.SalesTerritories.AsNoTracking().AsQueryable();

        if (!request.IncludeInactive)
            query = query.Where(t => t.IsActive);

        var territories = await query
            .OrderBy(t => t.Code)
            .Select(t => new SalesTerritoryDto(t.Id, t.Code, t.Name, t.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<SalesTerritoryDto>>(territories);
    }
}
