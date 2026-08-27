using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.ItemTags.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.ItemTags.Queries.ListItemTags;

public sealed class ListItemTagsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListItemTagsQuery, Result<IReadOnlyList<ItemTagDto>>>
{
    public async Task<Result<IReadOnlyList<ItemTagDto>>> Handle(ListItemTagsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.ItemTags.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(t => t.IsActive);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(t => t.Name.Contains(search));
        }

        var tags = await query
            .OrderBy(t => t.Name)
            .Select(t => new ItemTagDto(t.Id, t.Name, t.ArabicName, t.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ItemTagDto>>(tags);
    }
}
