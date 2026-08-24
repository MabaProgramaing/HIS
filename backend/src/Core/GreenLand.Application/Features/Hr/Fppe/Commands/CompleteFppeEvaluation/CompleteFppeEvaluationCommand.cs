using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Fppe.Commands.CompleteFppeEvaluation;

public sealed record CompleteFppeEvaluationCommand(Guid Id, FppeFinalDecision FinalDecision, DateOnly? ActualPeriodEnd) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:fppe:write";
}
