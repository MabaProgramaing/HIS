using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.SetOnboardingTemplateActive;

public sealed record SetOnboardingTemplateActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:onboarding:write";
}
