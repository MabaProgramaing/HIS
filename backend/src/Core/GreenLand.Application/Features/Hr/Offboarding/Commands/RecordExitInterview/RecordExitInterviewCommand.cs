using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.RecordExitInterview;

public sealed record RecordExitInterviewCommand(Guid CaseId, string? Notes) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:offboarding:write";
}
