using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Interviews.Commands.RescheduleInterview;

public sealed record RescheduleInterviewCommand(Guid Id, DateTimeOffset NewScheduledAt) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:interviews:write";
}
