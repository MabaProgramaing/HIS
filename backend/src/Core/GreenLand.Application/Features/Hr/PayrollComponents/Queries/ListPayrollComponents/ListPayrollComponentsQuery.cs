using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollComponents.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PayrollComponents.Queries.ListPayrollComponents;

public sealed record ListPayrollComponentsQuery(PayrollComponentType? ComponentType, bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<PayrollComponentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-components:read";
}
