using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Assets.DTOs;

namespace GreenLand.Application.Features.Hr.Assets.Queries.GetEmployeeAssetById;

public sealed record GetEmployeeAssetByIdQuery(Guid Id) : IQuery<Result<EmployeeAssetDto>>, IRequirePermission
{
    public string PermissionCode => "hr:assets:read";
}
