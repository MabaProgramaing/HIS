using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.RecordExitInterview;

public sealed record RecordExitInterviewCommand(
    Guid CaseId,
    string? ManagerFeedback,
    string? WorkEnvironmentFeedback,
    string? CompensationFeedback,
    string? CareerFeedback,
    bool? RehireRecommended,
    string? Notes) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:offboarding:write";

    public string EntityName => "OffboardingCase";

    public string? EntityId => CaseId.ToString();
}
