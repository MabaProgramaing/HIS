using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Privileges.DTOs;

namespace GreenLand.Application.Features.Hr.Privileges.Queries.GetPrivilegeRequestById;

public sealed record GetPrivilegeRequestByIdQuery(Guid Id) : IQuery<Result<PrivilegeRequestDto>>, IRequirePermission
{
    public string PermissionCode => "hr:privileges:read";
}
