using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CloseOffboardingCase;

public sealed record CloseOffboardingCaseCommand(Guid CaseId, bool RehireEligible, string? RehireNotes, string? ClosureNotes)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:offboarding:write";
}
