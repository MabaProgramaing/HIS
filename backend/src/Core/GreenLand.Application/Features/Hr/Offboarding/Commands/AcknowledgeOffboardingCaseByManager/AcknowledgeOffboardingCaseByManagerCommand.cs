using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.AcknowledgeOffboardingCaseByManager;

public sealed record AcknowledgeOffboardingCaseByManagerCommand(Guid CaseId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:offboarding:write";
}
