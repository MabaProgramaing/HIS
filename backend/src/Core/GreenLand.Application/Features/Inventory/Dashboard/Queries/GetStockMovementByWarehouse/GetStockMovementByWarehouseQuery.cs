using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Dashboard.DTOs;

namespace GreenLand.Application.Features.Inventory.Dashboard.Queries.GetStockMovementByWarehouse;

public sealed record GetStockMovementByWarehouseQuery(int MonthsBack)
    : IQuery<Result<StockMovementByWarehouseReportDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:dashboard:read";
}
