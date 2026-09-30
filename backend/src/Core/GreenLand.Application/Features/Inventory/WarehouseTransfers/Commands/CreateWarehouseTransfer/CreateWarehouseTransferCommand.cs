using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.WarehouseTransfers.Commands.CreateWarehouseTransfer;

public sealed record CreateWarehouseTransferLineInput(Guid ItemId, decimal Quantity);

public sealed record CreateWarehouseTransferCommand(
    Guid SourceWarehouseId,
    Guid DestinationWarehouseId,
    string? ReferenceNumber,
    IReadOnlyList<CreateWarehouseTransferLineInput> Lines) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:transfers:write";

    public string EntityName => "WarehouseTransfer";

    public IEnumerable<Guid?> WarehouseIds => [SourceWarehouseId, DestinationWarehouseId];
}
