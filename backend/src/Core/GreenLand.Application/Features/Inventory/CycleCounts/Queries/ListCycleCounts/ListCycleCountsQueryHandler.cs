using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.CycleCounts.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Queries.ListCycleCounts;

public sealed class ListCycleCountsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCycleCountsQuery, Result<CursorPagedResult<CycleCountSummaryDto>>>
{
    public async Task<Result<CursorPagedResult<CycleCountSummaryDto>>> Handle(
        ListCycleCountsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CycleCounts.AsNoTracking();
        query = query.InFacility(dbContext, request.FacilityId, c => c.WarehouseId);

        if (request.WarehouseId is not null)
            query = query.Where(c => c.WarehouseId == request.WarehouseId);

        if (request.Status is not null)
            query = query.Where(c => c.Status == request.Status);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(c => c.Number.Contains(search));
        }

        // Counted over the filters but before the cursor narrows the query: the cursor means
        // "rows after this one", so counting with it applied would report a smaller total on
        // every page rather than the size of the filtered set.
        var totalCount = await query.CountAsync(cancellationToken);

        if (request.AfterId is { } afterId)
            query = query.Where(c => c.Id.CompareTo(afterId) < 0);

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var cycleCounts = await query
            .OrderByDescending(c => c.Id)
            .Take(pageSize + 1)
            .Join(dbContext.Warehouses.AsNoTracking(), c => c.WarehouseId, w => w.Id, (c, warehouse) => new CycleCountSummaryDto(
                c.Id, c.Number, c.WarehouseId, warehouse.Name, warehouse.ArabicName, c.ScheduledDate, c.Status, c.Lines.Count, c.CreatedAt))
            .ToListAsync(cancellationToken);

        var hasMore = cycleCounts.Count > pageSize;
        var pageItems = hasMore ? cycleCounts.Take(pageSize).ToList() : cycleCounts;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<CycleCountSummaryDto>(pageItems, nextCursor, totalCount));
    }
}
