using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Employees.DTOs;

namespace GreenLand.Application.Features.Hr.Employees.Queries.ListEmployees;

public sealed record ListEmployeesQuery(
    Guid? FacilityId = null,
    Guid? OrgUnitId = null,
    string? Search = null,
    bool IncludeInactive = false,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<EmployeeDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:employees:read";
}
