using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.DTOs;

namespace GreenLand.Application.Features.Inventory.WarehouseTransfers.Queries.ListWarehouseTransfers;

public sealed record ListWarehouseTransfersQuery(
    Guid? WarehouseId,
    string? Search,
    Guid? AfterId,
    int PageSize = 20) : IQuery<Result<CursorPagedResult<WarehouseTransferSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "inventory:transfers:read";
}
