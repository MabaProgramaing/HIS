using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PayrollRuns.DTOs;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Queries.ListPayrollRunApprovals;

public sealed record ListPayrollRunApprovalsQuery(Guid PayrollRunId) : IQuery<Result<List<PayrollRunApprovalDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-runs:read";
}
