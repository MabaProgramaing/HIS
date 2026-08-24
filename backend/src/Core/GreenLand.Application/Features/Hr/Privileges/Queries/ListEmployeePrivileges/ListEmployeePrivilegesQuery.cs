using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Privileges.DTOs;

namespace GreenLand.Application.Features.Hr.Privileges.Queries.ListEmployeePrivileges;

public sealed record ListEmployeePrivilegesQuery(Guid EmployeeId) : IQuery<Result<List<PrivilegeHistoryDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:privileges:read";
}
