using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.ReversePayrollRun;

/// <summary>Spec §128's "Reverse" business action: marks the original run reversed and creates a brand-new,
/// already-locked mirror run whose payslips negate every original line -- never deletes or edits the
/// original.</summary>
public sealed record ReversePayrollRunCommand(Guid PayrollRunId, string ReversalRunNumber, string Reason) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:payroll-runs:write";

    public string EntityName => "PayrollRun";

    public string? EntityId => PayrollRunId.ToString();
}
