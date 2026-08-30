using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.CalculatePayrollRun;

/// <summary>Runs the Payroll Calculation Runner for every active employee in the run's scope (the run's
/// facility, or every facility when null) and advances the run to Calculated. Safe to call again while
/// still <see cref="Domain.Entities.Hr.PayrollRunStatus.Calculated"/> to recompute after a correction.</summary>
public sealed record CalculatePayrollRunCommand(Guid PayrollRunId) : ICommand<Result<int>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:payroll-runs:write";

    public string EntityName => "PayrollRun";

    public string? EntityId => PayrollRunId.ToString();
}
