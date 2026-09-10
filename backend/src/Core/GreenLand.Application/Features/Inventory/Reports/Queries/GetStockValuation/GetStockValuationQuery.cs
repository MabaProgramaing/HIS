using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Reports.DTOs;

namespace GreenLand.Application.Features.Inventory.Reports.Queries.GetStockValuation;

public sealed record GetStockValuationQuery(Guid? WarehouseId, string? Search, Guid? FacilityId = null)
    : IQuery<Result<StockValuationReportDto>>, IRequirePermission, IFacilityScopedReportQuery
{
    // Spec §31.1 names Cost View as a permission in its own right: a storekeeper who may see
    // quantities has no automatic right to see what the hospital paid.
    public string PermissionCode => "inventory:cost:view";

    /// <summary>
    /// Corrected in place by FacilityScopeBehavior before the handler sees it, so a caller cannot
    /// widen their own reach by passing someone else's facility — or none.
    /// </summary>
    public Guid? FacilityId { get; set; } = FacilityId;

    /// <summary>Inventory's own, so a storekeeper's reach is not decided by an HR report permission.</summary>
    public string CrossFacilityPermissionCode => "inventory:reports:cross-facility:read";
}
