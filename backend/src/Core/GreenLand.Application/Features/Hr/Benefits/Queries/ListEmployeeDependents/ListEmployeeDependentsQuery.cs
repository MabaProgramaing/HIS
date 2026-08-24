using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Benefits.DTOs;

namespace GreenLand.Application.Features.Hr.Benefits.Queries.ListEmployeeDependents;

public sealed record ListEmployeeDependentsQuery(Guid EmployeeId) : IQuery<Result<List<EmployeeDependentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:benefits:read";
}
