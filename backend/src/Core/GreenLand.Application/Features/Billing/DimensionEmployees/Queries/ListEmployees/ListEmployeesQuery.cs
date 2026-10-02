using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.DimensionEmployees.DTOs;

namespace GreenLand.Application.Features.Billing.DimensionEmployees.Queries.ListEmployees;

public sealed record ListEmployeesQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<EmployeeDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:dimension-employees:read";
}
