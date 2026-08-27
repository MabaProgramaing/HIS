using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CompleteOffboardingHrReview;

public sealed record CompleteOffboardingHrReviewCommand(Guid CaseId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:offboarding:write";
}
