using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Departments.DTOs;

namespace GreenLand.Application.Features.Billing.Departments.Queries.ListDepartments;

public sealed record ListDepartmentsQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<DepartmentDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:departments:read";
}
