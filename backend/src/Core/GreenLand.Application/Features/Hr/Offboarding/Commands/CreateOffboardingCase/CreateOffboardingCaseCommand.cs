using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CreateOffboardingCase;

public sealed record CreateOffboardingCaseCommand(
    Guid EmployeeId, TerminationReason TerminationReason, DateOnly NoticeDate, DateOnly LastWorkingDate, string InitiatedBy)
    : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:offboarding:write";

    public string EntityName => "OffboardingCase";
}
