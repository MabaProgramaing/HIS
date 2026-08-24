using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Items.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Items.Queries.ListItems;

public sealed class ListItemsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListItemsQuery, Result<CursorPagedResult<ItemDto>>>
{
    public async Task<Result<CursorPagedResult<ItemDto>>> Handle(ListItemsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Items.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(i => i.Code.Contains(search) || i.Name.Contains(search));
        }

        if (request.AfterId is not null)
        {
            var afterItem = await dbContext.Items.AsNoTracking()
                .Where(i => i.Id == request.AfterId)
                .Select(i => new { i.Code, i.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterItem is not null)
            {
                query = query.Where(i => i.Code.CompareTo(afterItem.Code) > 0
                    || (i.Code == afterItem.Code && i.Id.CompareTo(afterItem.Id) > 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var items = await query
            .OrderBy(i => i.Code).ThenBy(i => i.Id)
            .Take(pageSize + 1)
            .Join(dbContext.ItemCategories.AsNoTracking(), i => i.CategoryId, c => c.Id, (i, c) => new { i, c })
            .Join(dbContext.UnitsOfMeasure.AsNoTracking(), x => x.i.BaseUomId, u => u.Id, (x, u) => new ItemDto(
                x.i.Id,
                x.i.Code,
                x.i.Name,
                x.i.ArabicName,
                x.i.Description,
                x.i.Barcode,
                x.i.CategoryId,
                x.c.Name,
                x.i.BaseUomId,
                u.Code,
                x.i.LotTrackingRequired,
                x.i.ExpiryTrackingRequired,
                x.i.MinQuantity,
                x.i.IsActive,
                x.i.CreatedAt))
            .ToListAsync(cancellationToken);

        var hasMore = items.Count > pageSize;
        var pageItems = hasMore ? items.Take(pageSize).ToList() : items;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<ItemDto>(pageItems, nextCursor));
    }
}
