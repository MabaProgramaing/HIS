using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Committees.DTOs;

namespace GreenLand.Application.Features.Hr.Committees.Commands.RecordMeetingAttendance;

/// <summary>Additive and idempotent -- callable multiple times as attendees actually arrive (e.g. latecomers
/// after the meeting is already marked <see cref="GreenLand.Domain.Entities.Hr.CommitteeMeetingStatus.Held"/>).
/// Returns the meeting's real, freshly-computed attendee count and quorum status.</summary>
public sealed record RecordMeetingAttendanceCommand(Guid CommitteeMeetingId, IReadOnlyList<Guid> EmployeeIds)
    : ICommand<Result<CommitteeMeetingDto>>, IRequirePermission
{
    public string PermissionCode => "hr:committees:write";
}
