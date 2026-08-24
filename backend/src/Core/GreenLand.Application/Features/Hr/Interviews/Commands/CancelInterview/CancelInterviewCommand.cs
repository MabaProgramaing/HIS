using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Interviews.Commands.CancelInterview;

public sealed record CancelInterviewCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:interviews:write";
}
