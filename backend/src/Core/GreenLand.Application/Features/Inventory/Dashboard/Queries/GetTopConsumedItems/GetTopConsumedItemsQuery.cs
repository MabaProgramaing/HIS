using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Dashboard.DTOs;

namespace GreenLand.Application.Features.Inventory.Dashboard.Queries.GetTopConsumedItems;

public sealed record GetTopConsumedItemsQuery(int Top, int MonthsBack, Guid? WarehouseId)
    : IQuery<Result<TopConsumedItemsReportDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:dashboard:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}
