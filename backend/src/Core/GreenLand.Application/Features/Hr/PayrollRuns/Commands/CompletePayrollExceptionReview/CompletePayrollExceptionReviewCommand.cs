using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.CompletePayrollExceptionReview;

public sealed record CompletePayrollExceptionReviewCommand(Guid PayrollRunId, bool AcknowledgeExceptions = false)
    : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:payroll-runs:write";

    public string EntityName => "PayrollRun";

    public string? EntityId => PayrollRunId.ToString();
}
