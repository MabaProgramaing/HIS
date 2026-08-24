using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.PurchaseOrders.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Queries.ListPurchaseOrders;

public sealed class ListPurchaseOrdersQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPurchaseOrdersQuery, Result<CursorPagedResult<PurchaseOrderSummaryDto>>>
{
    public async Task<Result<CursorPagedResult<PurchaseOrderSummaryDto>>> Handle(
        ListPurchaseOrdersQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PurchaseOrders.AsNoTracking();

        if (request.Status is not null)
            query = query.Where(p => p.Status == request.Status);

        if (request.SupplierId is not null)
            query = query.Where(p => p.SupplierId == request.SupplierId);

        if (request.WarehouseId is not null)
            query = query.Where(p => p.WarehouseId == request.WarehouseId);

        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var search = request.Search.Trim();
            query = query.Where(p => p.Number.Contains(search));
        }

        if (request.AfterId is not null)
        {
            var afterOrder = await dbContext.PurchaseOrders.AsNoTracking()
                .Where(p => p.Id == request.AfterId)
                .Select(p => new { p.CreatedAt, p.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterOrder is not null)
            {
                query = query.Where(p => p.CreatedAt < afterOrder.CreatedAt
                    || (p.CreatedAt == afterOrder.CreatedAt && p.Id.CompareTo(afterOrder.Id) < 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var orders = await query
            .OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id)
            .Take(pageSize + 1)
            .Join(dbContext.Suppliers.AsNoTracking(), p => p.SupplierId, s => s.Id, (p, s) => new { p, s })
            .Join(dbContext.Warehouses.AsNoTracking(), x => x.p.WarehouseId, w => w.Id, (x, w) => new PurchaseOrderSummaryDto(
                x.p.Id, x.p.Number, x.s.Name, w.Name, x.p.Status, x.p.CreatedAt))
            .ToListAsync(cancellationToken);

        var hasMore = orders.Count > pageSize;
        var pageItems = hasMore ? orders.Take(pageSize).ToList() : orders;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<PurchaseOrderSummaryDto>(pageItems, nextCursor));
    }
}
