using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Dashboard.DTOs;

namespace GreenLand.Application.Features.Inventory.Dashboard.Queries.GetTopConsumedItems;

public sealed record GetTopConsumedItemsQuery(int Top, int MonthsBack, Guid? WarehouseId)
    : IQuery<Result<TopConsumedItemsReportDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:dashboard:read";
}
