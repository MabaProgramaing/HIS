using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.ApprovePayrollRun;

public sealed record ApprovePayrollRunCommand(Guid PayrollRunId, Guid ApproverId, string? Comments) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-runs:write";
}
