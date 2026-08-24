using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.RejectPayrollRun;

public sealed record RejectPayrollRunCommand(Guid PayrollRunId, Guid ApproverId, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-runs:write";
}
