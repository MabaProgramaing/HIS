using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using MediatR;

namespace GreenLand.Application.Features.Inventory.Ledger.Commands.RebuildStockBalance;

/// <summary>
/// Reconstructs the <see cref="Domain.Entities.Inventory.StockBalance"/> projection from the
/// authoritative InventoryTransaction ledger (spec §2, §23.2). Scope to one item/warehouse, or the
/// whole table when both are null. Used for reconciliation and after a bulk import.
/// </summary>
public sealed record RebuildStockBalanceCommand(Guid? ItemId = null, Guid? WarehouseId = null)
    : ICommand<Result<int>>, IRequirePermission, IWarehouseScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:ledger:write";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];

    public string EntityName => "StockBalance";

    public string? Summary => $"Stock balances rebuilt from the ledger (item {ItemId?.ToString() ?? "all"}, warehouse {WarehouseId?.ToString() ?? "all"})";
}

public sealed class RebuildStockBalanceCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<RebuildStockBalanceCommand, Result<int>>
{
    public async Task<Result<int>> Handle(RebuildStockBalanceCommand request, CancellationToken cancellationToken)
    {
        var rows = await StockBalanceProjector.RebuildAsync(dbContext, request.ItemId, request.WarehouseId, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success(rows);
    }
}
