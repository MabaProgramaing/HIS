using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.AssetCategories.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.AssetCategories.Queries.ListAssetCategories;

public sealed class ListAssetCategoriesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAssetCategoriesQuery, Result<IReadOnlyList<AssetCategoryDto>>>
{
    public async Task<Result<IReadOnlyList<AssetCategoryDto>>> Handle(ListAssetCategoriesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.AssetCategories.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(x => x.IsActive);

        var items = await query
            .OrderBy(x => x.Code)
            .Select(x => new AssetCategoryDto(x.Id, x.Code, x.Name, x.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<AssetCategoryDto>>(items);
    }
}
