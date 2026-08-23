using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Ledger.DTOs;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;

/// <summary>
/// StockBalance is never stored -- it's always derived by summing the immutable ledger, per the
/// "stock balances must be reconstructable from the ledger" rule (spec section 10 / rule 18).
/// </summary>
public sealed class GetStockBalanceQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetStockBalanceQuery, Result<StockBalanceDto>>
{
    public async Task<Result<StockBalanceDto>> Handle(GetStockBalanceQuery request, CancellationToken cancellationToken)
    {
        var quantityOnHand = await ComputeBalanceAsync(dbContext, request.ItemId, request.WarehouseId, cancellationToken);

        return Result.Success(new StockBalanceDto(request.ItemId, request.WarehouseId, quantityOnHand));
    }

    internal static async Task<decimal> ComputeBalanceAsync(
        IApplicationDbContext dbContext, Guid itemId, Guid warehouseId, CancellationToken cancellationToken)
    {
        var transactions = await dbContext.InventoryTransactions
            .AsNoTracking()
            .Where(t => t.ItemId == itemId && t.WarehouseId == warehouseId)
            .Select(t => new { t.Type, t.Quantity })
            .ToListAsync(cancellationToken);

        return transactions.Sum(t => InventoryTransaction.IsInbound(t.Type) ? t.Quantity : -t.Quantity);
    }
}
