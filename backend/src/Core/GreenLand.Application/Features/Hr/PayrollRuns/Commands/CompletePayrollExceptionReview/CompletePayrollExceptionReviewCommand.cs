using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.CompletePayrollExceptionReview;

public sealed record CompletePayrollExceptionReviewCommand(Guid PayrollRunId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:payroll-runs:write";
}
