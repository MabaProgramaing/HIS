using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.ItemCategories.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.ItemCategories.Queries.ListItemCategories;

public sealed class ListItemCategoriesQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListItemCategoriesQuery, Result<IReadOnlyList<ItemCategoryDto>>>
{
    public async Task<Result<IReadOnlyList<ItemCategoryDto>>> Handle(ListItemCategoriesQuery request, CancellationToken cancellationToken)
    {
        var categories = await dbContext.ItemCategories
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .Select(c => new ItemCategoryDto(c.Id, c.Code, c.Name, c.ArabicName, c.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ItemCategoryDto>>(categories);
    }
}
