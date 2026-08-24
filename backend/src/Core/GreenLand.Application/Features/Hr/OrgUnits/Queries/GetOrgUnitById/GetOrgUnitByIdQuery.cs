using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OrgUnits.DTOs;

namespace GreenLand.Application.Features.Hr.OrgUnits.Queries.GetOrgUnitById;

public sealed record GetOrgUnitByIdQuery(Guid Id) : IQuery<Result<OrgUnitDto>>, IRequirePermission
{
    public string PermissionCode => "hr:org-units:read";
}
