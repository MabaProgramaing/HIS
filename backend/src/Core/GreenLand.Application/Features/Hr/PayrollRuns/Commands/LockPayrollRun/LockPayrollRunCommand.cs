using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.LockPayrollRun;

/// <summary>The spec §128 immutability gate: locks the run and, in the same call, every child
/// <see cref="Domain.Entities.Hr.Payslip"/> -- after this, no payslip in the run has a numeric-edit path
/// reachable from any command.</summary>
public sealed record LockPayrollRunCommand(Guid PayrollRunId) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:payroll-runs:write";

    public string EntityName => "PayrollRun";

    public string? EntityId => PayrollRunId.ToString();
}
