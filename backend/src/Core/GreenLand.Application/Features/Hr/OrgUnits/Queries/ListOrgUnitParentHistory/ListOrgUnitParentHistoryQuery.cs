using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OrgUnits.DTOs;

namespace GreenLand.Application.Features.Hr.OrgUnits.Queries.ListOrgUnitParentHistory;

public sealed record ListOrgUnitParentHistoryQuery(Guid OrgUnitId) : IQuery<Result<IReadOnlyList<OrgUnitParentHistoryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:org-units:read";
}
