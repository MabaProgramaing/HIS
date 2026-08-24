using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollRuns.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Queries.ListPayrollRuns;

public sealed record ListPayrollRunsQuery(Guid? FacilityId, PayrollRunStatus? Status)
    : IQuery<Result<IReadOnlyList<PayrollRunDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-runs:read";
}
