using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Ledger.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Ledger.Queries.ListInventoryTransactions;

public sealed class ListInventoryTransactionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListInventoryTransactionsQuery, Result<CursorPagedResult<InventoryTransactionDto>>>
{
    public async Task<Result<CursorPagedResult<InventoryTransactionDto>>> Handle(
        ListInventoryTransactionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.InventoryTransactions.AsNoTracking();

        if (request.ItemId is not null)
            query = query.Where(t => t.ItemId == request.ItemId);

        if (request.WarehouseId is not null)
            query = query.Where(t => t.WarehouseId == request.WarehouseId);

        if (request.AfterId is not null)
        {
            var afterTransaction = await dbContext.InventoryTransactions.AsNoTracking()
                .Where(t => t.Id == request.AfterId)
                .Select(t => new { t.CreatedAt, t.Id })
                .FirstOrDefaultAsync(cancellationToken);

            if (afterTransaction is not null)
            {
                query = query.Where(t => t.CreatedAt < afterTransaction.CreatedAt
                    || (t.CreatedAt == afterTransaction.CreatedAt && t.Id.CompareTo(afterTransaction.Id) < 0));
            }
        }

        var pageSize = request.PageSize <= 0 ? 20 : request.PageSize;

        var transactions = await query
            .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
            .Take(pageSize + 1)
            .Join(dbContext.Items.AsNoTracking(), t => t.ItemId, i => i.Id, (t, i) => new { t, i })
            .Join(dbContext.Warehouses.AsNoTracking(), x => x.t.WarehouseId, w => w.Id, (x, w) => new InventoryTransactionDto(
                x.t.Id,
                x.t.Type,
                x.t.ItemId,
                x.i.Code,
                x.t.WarehouseId,
                w.Code,
                x.t.LocationId,
                x.t.Quantity,
                x.t.ReferenceNumber,
                x.t.ReasonCode,
                x.t.ReversalOfTransactionId,
                x.t.CreatedAt,
                x.t.CreatedBy))
            .ToListAsync(cancellationToken);

        var hasMore = transactions.Count > pageSize;
        var pageItems = hasMore ? transactions.Take(pageSize).ToList() : transactions;
        var nextCursor = hasMore ? pageItems[^1].Id : (Guid?)null;

        return Result.Success(new CursorPagedResult<InventoryTransactionDto>(pageItems, nextCursor));
    }
}
