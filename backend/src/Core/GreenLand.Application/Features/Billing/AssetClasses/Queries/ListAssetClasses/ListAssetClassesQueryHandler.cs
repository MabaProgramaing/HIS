using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.AssetClasses.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.AssetClasses.Queries.ListAssetClasses;

public sealed class ListAssetClassesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAssetClassesQuery, Result<IReadOnlyList<AssetClassDto>>>
{
    public async Task<Result<IReadOnlyList<AssetClassDto>>> Handle(ListAssetClassesQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.AssetClasses.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(x => x.IsActive);

        if (request.AssetCategoryId is { } categoryId)
            query = query.Where(x => x.AssetCategoryId == categoryId);

        var classes = await query.OrderBy(x => x.Code).ToListAsync(cancellationToken);

        var categoryIds = classes.Select(c => c.AssetCategoryId).Distinct().ToList();
        var categoriesById = await dbContext.AssetCategories.AsNoTracking()
            .Where(c => categoryIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Code, cancellationToken);

        var dtos = classes
            .Select(c => new AssetClassDto(c.Id, c.Code, c.Name, c.AssetCategoryId, categoriesById[c.AssetCategoryId], c.IsActive))
            .ToList();

        return Result.Success<IReadOnlyList<AssetClassDto>>(dtos);
    }
}
