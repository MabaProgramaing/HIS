using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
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
        if (!await FacilityScope.ContainsWarehouseAsync(dbContext, request.FacilityId, request.WarehouseId, cancellationToken))
            return Result.Failure<StockBalanceDto>(Error.NotFound("Warehouse.NotFound", $"Warehouse '{request.WarehouseId}' was not found."));

        var quantityOnHand = await ComputeBalanceAsync(dbContext, request.ItemId, request.WarehouseId, cancellationToken);

        return Result.Success(new StockBalanceDto(request.ItemId, request.WarehouseId, quantityOnHand));
    }

    /// <summary>
    /// One conditional SUM in the database rather than every ledger row of the scope pulled into
    /// memory and added up here. <c>InboundTypes.Contains</c> is what makes the sign translate (see the
    /// note on that field); a call to <c>IsInbound</c> would not.
    /// </summary>
    internal static async Task<decimal> ComputeBalanceAsync(
        IApplicationDbContext dbContext, Guid itemId, Guid warehouseId, CancellationToken cancellationToken)
    {
        return await dbContext.InventoryTransactions
            .AsNoTracking()
            .Where(t => t.ItemId == itemId && t.WarehouseId == warehouseId)
            .SumAsync(t => InventoryTransaction.InboundTypes.Contains(t.Type) ? t.Quantity : -t.Quantity, cancellationToken);
    }
}
