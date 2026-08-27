using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Reports.DTOs;

namespace GreenLand.Application.Features.Inventory.Reports.Queries.GetWarehouseShortages;

public sealed record GetWarehouseShortagesQuery(Guid? WarehouseId, string? Search)
    : IQuery<Result<WarehouseShortageReportDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:reports:read";
}
