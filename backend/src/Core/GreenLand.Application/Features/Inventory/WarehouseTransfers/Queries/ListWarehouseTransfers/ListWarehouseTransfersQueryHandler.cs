using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.WarehouseTransfers.Queries.ListWarehouseTransfers;

public sealed class ListWarehouseTransfersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWarehouseTransfersQuery, Result<CursorPagedResult<WarehouseTransferSummaryDto>>>
{
    public async Task<Result<CursorPagedResult<WarehouseTransferSummaryDto>>> Handle(
        ListWarehouseTransfersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.WarehouseTransfers.AsNoTracking();
        query = query.InFacility(dbContext, request.FacilityId, t => t.SourceWarehouseId, t => t.DestinationWarehouseId);

        if (request.WarehouseId is not null)
        {
            query = query.Where(t =>
                t.SourceWarehouseId == request.WarehouseId || t.DestinationWarehouseId == request.WarehouseId);
        }

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(t => t.Number.Contains(search));
        }

        // Counted over the filters but before the cursor narrows the query: the cursor means
        // "rows after this one", so counting with it applied would report a smaller total on
        // every page rather than the size of the filtered set.
        var totalCount = await query.CountAsync(cancellationToken);

        if (request.AfterId is { } afterId)
            query = query.Where(t => t.Id.CompareTo(afterId) < 0);

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var transfers = await query
            .OrderByDescending(t => t.Id)
            .Take(pageSize + 1)
            .Join(dbContext.Warehouses.AsNoTracking(), t => t.SourceWarehouseId, w => w.Id, (t, source) => new { t, source })
            .Join(dbContext.Warehouses.AsNoTracking(), x => x.t.DestinationWarehouseId, w => w.Id, (x, destination) => new WarehouseTransferSummaryDto(
                x.t.Id, x.t.Number, x.source.Name, x.source.ArabicName, destination.Name, destination.ArabicName, x.t.Status, x.t.ReferenceNumber, x.t.CreatedAt))
            .ToListAsync(cancellationToken);

        var hasMore = transfers.Count > pageSize;
        var pageItems = hasMore ? transfers.Take(pageSize).ToList() : transfers;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<WarehouseTransferSummaryDto>(pageItems, nextCursor, totalCount));
    }
}
