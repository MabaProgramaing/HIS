using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.StartOffboardingClearance;

public sealed record StartOffboardingClearanceCommand(Guid CaseId) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:offboarding:write";

    public string EntityName => "OffboardingCase";

    public string? EntityId => CaseId.ToString();
}
