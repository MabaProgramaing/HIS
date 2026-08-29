using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.RejectPayrollRun;

public sealed record RejectPayrollRunCommand(Guid PayrollRunId, Guid ApproverId, string Reason)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:payroll-runs:write";

    public string EntityName => "PayrollRun";

    public string? EntityId => PayrollRunId.ToString();
}
