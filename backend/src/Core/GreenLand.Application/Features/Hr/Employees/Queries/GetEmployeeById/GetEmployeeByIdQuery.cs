using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Employees.DTOs;

namespace GreenLand.Application.Features.Hr.Employees.Queries.GetEmployeeById;

public sealed record GetEmployeeByIdQuery(Guid Id) : IQuery<Result<EmployeeDto>>, IRequirePermission
{
    public string PermissionCode => "hr:employees:read";
}
