using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Committees.Commands.ScheduleCommitteeMeeting;

public sealed record ScheduleCommitteeMeetingCommand(Guid CommitteeId, DateTimeOffset ScheduledAt, int QuorumRequired)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:committees:write";
}
