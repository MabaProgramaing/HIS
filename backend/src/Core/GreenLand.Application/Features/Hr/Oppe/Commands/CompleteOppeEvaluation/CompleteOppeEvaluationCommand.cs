using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Oppe.Commands.CompleteOppeEvaluation;

public sealed record CompleteOppeEvaluationCommand(Guid Id, Guid ReviewerId, OppeResult OverallResult)
    : ICommand<Result>, IRequirePermission, IRequireCallerAsApprover
{
    public string PermissionCode => "hr:oppe:write";

    Guid IRequireCallerAsApprover.ApproverId => ReviewerId;
}
