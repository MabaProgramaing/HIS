using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.HrRequestTypes.DTOs;

namespace GreenLand.Application.Features.Hr.HrRequestTypes.Queries.ListHrRequestTypes;

public sealed record ListHrRequestTypesQuery(bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<HrRequestTypeDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:request-types:read";
}
