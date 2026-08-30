using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Reports.DTOs;

namespace GreenLand.Application.Features.Inventory.Reports.Queries.GetStockValuation;

public sealed record GetStockValuationQuery(Guid? WarehouseId, string? Search)
    : IQuery<Result<StockValuationReportDto>>, IRequirePermission
{
    // Spec §31.1 names Cost View as a permission in its own right: a storekeeper who may see
    // quantities has no automatic right to see what the hospital paid.
    public string PermissionCode => "inventory:cost:view";
}
