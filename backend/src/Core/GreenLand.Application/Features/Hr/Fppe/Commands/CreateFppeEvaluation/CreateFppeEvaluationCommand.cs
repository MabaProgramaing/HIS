using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Fppe.Commands.CreateFppeEvaluation;

public sealed record CreateFppeEvaluationCommand(
    Guid EmployeeId, FppeReason Reason, Guid? RelatedPrivilegeRequestId, DateOnly PeriodStart, DateOnly PeriodEnd, Guid ReviewerId, int? RequiredCases)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:fppe:write";
}
