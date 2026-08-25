using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Dashboard.DTOs;

namespace GreenLand.Application.Features.Inventory.Dashboard.Queries.GetConsumptionTrend;

public sealed record GetConsumptionTrendQuery(int MonthsBack, Guid? ItemId, Guid? WarehouseId)
    : IQuery<Result<ConsumptionTrendReportDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:dashboard:read";
}
