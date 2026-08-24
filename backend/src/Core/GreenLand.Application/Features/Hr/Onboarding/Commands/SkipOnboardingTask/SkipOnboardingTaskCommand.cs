using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.SkipOnboardingTask;

public sealed record SkipOnboardingTaskCommand(Guid Id, string? Reason) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:onboarding:write";
}
