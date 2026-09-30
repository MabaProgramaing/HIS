using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Employees.DTOs;

namespace GreenLand.Application.Features.Hr.Employees.Queries.ListEmployees;
[CrossFacilityByDesign(
    "NOT SETTLED (HIS-150). This reads across facilities today and nobody has decided that it should. It is an ordinary read over people, money or analytics, so the likely correct answer is IFacilityScopedReportQuery -- but making that change alters behaviour and is the follow-on, not this classification pass. Counted by FacilityScopeCoverageTests so it cannot be quietly forgotten.",
    Pending = true)]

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
