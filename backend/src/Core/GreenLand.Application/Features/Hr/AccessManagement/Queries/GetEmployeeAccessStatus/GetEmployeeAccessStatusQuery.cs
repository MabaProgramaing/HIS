using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AccessManagement.DTOs;

namespace GreenLand.Application.Features.Hr.AccessManagement.Queries.GetEmployeeAccessStatus;

public sealed record GetEmployeeAccessStatusQuery(Guid EmployeeId) : IQuery<Result<EmployeeAccessStatusDto>>, IRequirePermission
{
    public string PermissionCode => "hr:access-management:read";
}
