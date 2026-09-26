using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Issues.DTOs;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Issues.Queries.GetIssuesList;

/// <summary>
/// A read-optimized, filtered view over the inventory ledger restricted to Issue-type transactions --
/// there is no separate "issues" table. Presents issue history as its own document-like list instead
/// of it being buried in the generic transaction ledger.
/// </summary>
public sealed class GetIssuesListQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetIssuesListQuery, Result<CursorPagedResult<IssueLineDto>>>
{
    public async Task<Result<CursorPagedResult<IssueLineDto>>> Handle(
        GetIssuesListQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.InventoryTransactions.AsNoTracking()
            .Where(t => t.Type == InventoryTransactionType.Issue)
            // Issues belong to the site that issued them; the destination may be anywhere.
            .InFacility(dbContext, request.FacilityId, t => t.WarehouseId);

        if (request.WarehouseId is not null)
            query = query.Where(t => t.WarehouseId == request.WarehouseId);

        if (request.ItemId is not null)
            query = query.Where(t => t.ItemId == request.ItemId);

        if (request.DestinationWarehouseId is not null)
            query = query.Where(t => t.DestinationWarehouseId == request.DestinationWarehouseId);

        if (!string.IsNullOrWhiteSpace(request.ExecutedBy))
            query = query.Where(t => t.CreatedBy != null && t.CreatedBy.Contains(request.ExecutedBy));

        if (request.AfterId is { } afterId)
            query = query.Where(t => t.Id.CompareTo(afterId) < 0);

        // The date range is part of the WHERE clause, and the page size reaches the database as a
        // LIMIT. Both used to happen in memory -- SQLite, which only the test fixture uses, cannot
        // compare DateTimeOffset -- which meant three joins across the entire issue history were
        // materialised on every request and then all but twenty rows thrown away.
        if (request.FromDate is { } fromDate)
        {
            var fromDateTime = new DateTimeOffset(fromDate.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(t => t.CreatedAt >= fromDateTime);
        }

        if (request.ToDate is { } toDate)
        {
            var toDateTime = new DateTimeOffset(toDate.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero);
            query = query.Where(t => t.CreatedAt <= toDateTime);
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var page = await query
            .OrderByDescending(t => t.Id)
            .Join(dbContext.Items.AsNoTracking(), t => t.ItemId, i => i.Id, (t, i) => new { t, i })
            .Join(dbContext.Warehouses.AsNoTracking(), x => x.t.WarehouseId, w => w.Id, (x, w) => new { x.t, x.i, w })
            .GroupJoin(
                dbContext.Warehouses.AsNoTracking(),
                x => x.t.DestinationWarehouseId,
                dw => (Guid?)dw.Id,
                (x, destinationMatches) => new { x.t, x.i, x.w, destinationMatches })
            .SelectMany(
                x => x.destinationMatches.DefaultIfEmpty(),
                (x, destination) => new IssueLineDto(
                    x.t.Id,
                    x.t.ItemId,
                    x.i.Code,
                    x.i.Name,
                    x.i.ArabicName,
                    x.t.WarehouseId,
                    x.w.Code,
                    x.w.Name,
                    x.w.ArabicName,
                    x.t.Quantity,
                    x.t.ReferenceNumber,
                    x.t.ReasonCode,
                    x.t.DestinationWarehouseId,
                    destination != null ? destination.Code : null,
                    destination != null ? destination.Name : null,
                    destination != null ? destination.ArabicName : null,
                    x.t.LotNumber,
                    x.t.ExpiryDate,
                    x.t.CreatedAt,
                    x.t.CreatedBy))
            .Take(pageSize + 1)
            .ToListAsync(cancellationToken);

        var hasMore = page.Count > pageSize;
        var pageItems = hasMore ? page.Take(pageSize).ToList() : page;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<IssueLineDto>(pageItems, nextCursor));
    }
}
