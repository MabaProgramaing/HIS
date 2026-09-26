using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.GoodsReceipts.DTOs;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Queries.ListGoodsReceipts;

public sealed class ListGoodsReceiptsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListGoodsReceiptsQuery, Result<CursorPagedResult<GoodsReceiptSummaryDto>>>
{
    public async Task<Result<CursorPagedResult<GoodsReceiptSummaryDto>>> Handle(
        ListGoodsReceiptsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.GoodsReceipts.AsNoTracking();
        query = query.InFacility(dbContext, request.FacilityId, g => g.WarehouseId);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(g =>
                g.Number.Contains(search)
                || (g.ReferenceNumber != null && g.ReferenceNumber.Contains(search))
                || (g.DeliveryNoteNumber != null && g.DeliveryNoteNumber.Contains(search)));
        }

        if (request.Status is { } status)
            query = query.Where(g => g.Status == status);

        if (request.PurchaseOrderId is { } purchaseOrderId)
            query = query.Where(g => g.PurchaseOrderId == purchaseOrderId);

        if (request.WithOpenDiscrepanciesOnly == true)
            query = query.Where(g => g.Discrepancies.Any(d => d.Resolution == ReceiptDiscrepancyResolution.Pending));

        // Counted over the filters but before the cursor narrows the query: the cursor means
        // "rows after this one", so counting with it applied would report a smaller total on
        // every page rather than the size of the filtered set.
        var totalCount = await query.CountAsync(cancellationToken);

        if (request.AfterId is { } afterId)
            query = query.Where(g => g.Id.CompareTo(afterId) < 0);

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var receipts = await query
            .OrderByDescending(g => g.Id)
            .Take(pageSize + 1)
            .Join(dbContext.PurchaseOrders.AsNoTracking(), g => g.PurchaseOrderId, p => p.Id, (g, p) => new { g, p })
            .Join(dbContext.Suppliers.AsNoTracking(), x => x.p.SupplierId, s => s.Id, (x, s) => new { x.g, x.p, s })
            .Join(dbContext.Warehouses.AsNoTracking(), x => x.p.WarehouseId, w => w.Id, (x, w) => new GoodsReceiptSummaryDto(
                x.g.Id, x.g.Number, x.p.Id, x.p.Number, x.s.Name, x.s.ArabicName, w.Name, w.ArabicName, x.g.ReceivedAt,
                x.g.ReferenceNumber, x.g.Status, x.g.DeliveryNoteNumber, x.g.PackageCondition, x.g.Lines.Count,
                x.g.Discrepancies.Count(d => d.Resolution == ReceiptDiscrepancyResolution.Pending)))
            .ToListAsync(cancellationToken);

        var hasMore = receipts.Count > pageSize;
        var pageItems = hasMore ? receipts.Take(pageSize).ToList() : receipts;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<GoodsReceiptSummaryDto>(pageItems, nextCursor, totalCount));
    }
}
