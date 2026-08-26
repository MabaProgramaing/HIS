using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Committees.Commands.HoldCommitteeMeeting;

public sealed record HoldCommitteeMeetingCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:committees:write";
}
