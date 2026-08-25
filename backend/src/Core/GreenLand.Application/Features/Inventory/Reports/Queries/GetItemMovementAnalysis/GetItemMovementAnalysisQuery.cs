using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Reports.DTOs;

namespace GreenLand.Application.Features.Inventory.Reports.Queries.GetItemMovementAnalysis;

public sealed record GetItemMovementAnalysisQuery(Guid ItemId, int MonthsBack = 12)
    : IQuery<Result<ItemMovementAnalysisDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:reports:read";
}
