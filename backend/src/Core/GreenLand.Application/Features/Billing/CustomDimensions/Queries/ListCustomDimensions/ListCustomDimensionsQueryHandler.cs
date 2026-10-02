using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.CustomDimensions.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.CustomDimensions.Queries.ListCustomDimensions;

public sealed class ListCustomDimensionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCustomDimensionsQuery, Result<IReadOnlyList<CustomDimensionDto>>>
{
    public async Task<Result<IReadOnlyList<CustomDimensionDto>>> Handle(ListCustomDimensionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CustomDimensions.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(x => x.IsActive);

        var items = await query
            .OrderBy(x => x.Code)
            .Select(x => new CustomDimensionDto(x.Id, x.Code, x.Name, x.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<CustomDimensionDto>>(items);
    }
}
