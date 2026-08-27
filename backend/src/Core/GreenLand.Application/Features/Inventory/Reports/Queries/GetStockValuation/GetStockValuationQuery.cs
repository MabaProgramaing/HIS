using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Reports.DTOs;

namespace GreenLand.Application.Features.Inventory.Reports.Queries.GetStockValuation;

public sealed record GetStockValuationQuery(Guid? WarehouseId, string? Search)
    : IQuery<Result<StockValuationReportDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:reports:read";
}
