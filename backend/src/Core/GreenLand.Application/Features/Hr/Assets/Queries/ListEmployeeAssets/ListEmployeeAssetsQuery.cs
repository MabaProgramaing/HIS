using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Assets.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Assets.Queries.ListEmployeeAssets;

public sealed record ListEmployeeAssetsQuery(
    Guid? EmployeeId = null,
    AssetType? AssetType = null,
    EmployeeAssetStatus? Status = null,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<EmployeeAssetDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:assets:read";
}
