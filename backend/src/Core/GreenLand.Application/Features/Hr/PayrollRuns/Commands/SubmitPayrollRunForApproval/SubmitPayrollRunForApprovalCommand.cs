using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.SubmitPayrollRunForApproval;

public sealed record SubmitPayrollRunForApprovalCommand(Guid PayrollRunId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-runs:write";
}
