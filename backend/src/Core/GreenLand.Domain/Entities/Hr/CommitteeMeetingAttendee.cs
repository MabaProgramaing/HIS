using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One employee's recorded real attendance at a <see cref="CommitteeMeeting"/> (spec §207)
/// -- a proper child entity rather than a denormalized id list, so attendance can be queried and
/// audited like any other record.</summary>
public sealed class CommitteeMeetingAttendee : AuditableEntity
{
    public Guid CommitteeMeetingId { get; private set; }

    public Guid EmployeeId { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    private CommitteeMeetingAttendee()
    {
    }

    public static CommitteeMeetingAttendee Create(Guid committeeMeetingId, Guid employeeId, DateTimeOffset recordedAt)
    {
        if (committeeMeetingId == Guid.Empty)
            throw new ArgumentException("Committee meeting is required.", nameof(committeeMeetingId));

        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        return new CommitteeMeetingAttendee
        {
            CommitteeMeetingId = committeeMeetingId,
            EmployeeId = employeeId,
            RecordedAt = recordedAt
        };
    }
}
