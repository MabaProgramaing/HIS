using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.CreatePayrollRun;

public sealed record CreatePayrollRunCommand(
    string PayrollRunNumber, Guid? FacilityId, PayrollRunType RunType, DateOnly PayPeriodStart, DateOnly PayPeriodEnd, Guid? AdjustsPayrollRunId)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:payroll-runs:write";

    public string EntityName => "PayrollRun";
}
