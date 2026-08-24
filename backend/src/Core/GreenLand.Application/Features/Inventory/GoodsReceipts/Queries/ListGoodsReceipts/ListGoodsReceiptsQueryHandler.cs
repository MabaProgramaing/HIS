using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.GoodsReceipts.DTOs;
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

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(g => g.Number.Contains(search) || (g.ReferenceNumber != null && g.ReferenceNumber.Contains(search)));
        }

        if (request.AfterId is not null)
        {
            var afterReceipt = await dbContext.GoodsReceipts.AsNoTracking()
                .Where(g => g.Id == request.AfterId)
                .Select(g => new { g.ReceivedAt, g.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterReceipt is not null)
            {
                query = query.Where(g => g.ReceivedAt < afterReceipt.ReceivedAt
                    || (g.ReceivedAt == afterReceipt.ReceivedAt && g.Id.CompareTo(afterReceipt.Id) < 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var receipts = await query
            .OrderByDescending(g => g.ReceivedAt).ThenByDescending(g => g.Id)
            .Take(pageSize + 1)
            .Join(dbContext.PurchaseOrders.AsNoTracking(), g => g.PurchaseOrderId, p => p.Id, (g, p) => new { g, p })
            .Join(dbContext.Suppliers.AsNoTracking(), x => x.p.SupplierId, s => s.Id, (x, s) => new { x.g, x.p, s })
            .Join(dbContext.Warehouses.AsNoTracking(), x => x.p.WarehouseId, w => w.Id, (x, w) => new GoodsReceiptSummaryDto(
                x.g.Id, x.g.Number, x.p.Id, x.p.Number, x.s.Name, w.Name, x.g.ReceivedAt, x.g.ReferenceNumber))
            .ToListAsync(cancellationToken);

        var hasMore = receipts.Count > pageSize;
        var pageItems = hasMore ? receipts.Take(pageSize).ToList() : receipts;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<GoodsReceiptSummaryDto>(pageItems, nextCursor));
    }
}
