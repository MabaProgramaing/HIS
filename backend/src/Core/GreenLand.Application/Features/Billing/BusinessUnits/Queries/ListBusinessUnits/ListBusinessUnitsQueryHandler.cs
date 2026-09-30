using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.BusinessUnits.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.BusinessUnits.Queries.ListBusinessUnits;

public sealed class ListBusinessUnitsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListBusinessUnitsQuery, Result<IReadOnlyList<BusinessUnitDto>>>
{
    public async Task<Result<IReadOnlyList<BusinessUnitDto>>> Handle(ListBusinessUnitsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.BusinessUnits.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(x => x.IsActive);

        var items = await query
            .OrderBy(x => x.Code)
            .Select(x => new BusinessUnitDto(x.Id, x.Code, x.Name, x.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<BusinessUnitDto>>(items);
    }
}
