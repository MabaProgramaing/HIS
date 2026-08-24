using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.CancelPayrollRun;

public sealed record CancelPayrollRunCommand(Guid PayrollRunId, string Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-runs:write";
}
