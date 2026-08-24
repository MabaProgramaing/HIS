using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Interviews.Commands.MarkInterviewNoShow;

public sealed record MarkInterviewNoShowCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:interviews:write";
}
