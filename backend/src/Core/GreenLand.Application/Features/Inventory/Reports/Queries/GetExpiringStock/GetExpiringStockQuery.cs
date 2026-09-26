using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Reports.DTOs;

namespace GreenLand.Application.Features.Inventory.Reports.Queries.GetExpiringStock;

public sealed record GetExpiringStockQuery(Guid? WarehouseId, string? Search = null, int WithinDays = 90)
    : IQuery<Result<ExpiringStockReportDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    // The same code as the shortages and valuation reports beside it. This was the one inventory
    // request with no permission at all, so any signed-in user could read every warehouse's expiry.
    public string PermissionCode => "inventory:reports:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}
