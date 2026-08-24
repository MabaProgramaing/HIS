using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.CompleteOnboardingTask;

public sealed record CompleteOnboardingTaskCommand(Guid Id, string? EvidenceNote) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:onboarding:write";
}
