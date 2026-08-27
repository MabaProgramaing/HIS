namespace GreenLand.Application.Features.Hr.Committees.DTOs;

public sealed record CommitteeMeetingDto(
    Guid Id,
    Guid CommitteeId,
    string CommitteeName,
    DateTimeOffset ScheduledAt,
    string Status,
    int QuorumRequired,
    int AttendeeCount,
    bool IsQuorumMet,
    DateTimeOffset CreatedAt);

public sealed record CommitteeMeetingAttendeeDto(Guid Id, Guid EmployeeId, string EmployeeName, DateTimeOffset RecordedAt);

public sealed record CommitteeMeetingDetailDto(CommitteeMeetingDto Meeting, IReadOnlyList<CommitteeMeetingAttendeeDto> Attendees);
