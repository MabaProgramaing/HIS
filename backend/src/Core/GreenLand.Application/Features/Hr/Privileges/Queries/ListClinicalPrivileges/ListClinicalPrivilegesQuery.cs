using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Privileges.DTOs;

namespace GreenLand.Application.Features.Hr.Privileges.Queries.ListClinicalPrivileges;

public sealed record ListClinicalPrivilegesQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<ClinicalPrivilegeDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:privileges:read";
}
