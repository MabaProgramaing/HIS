using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One scheduled sitting of a <see cref="Committee"/> (spec §207). Attendance is recorded as real
/// <see cref="CommitteeMeetingAttendee"/> child rows rather than a denormalized count, so
/// <see cref="IsQuorumMet"/> is answering from actual attendance data the caller looked up -- not a
/// self-reported flag nobody can audit. Matching this codebase's convention of linking sibling entities
/// by foreign key rather than EF navigation collections (see <see cref="PrivilegeRequest"/>/
/// <see cref="PrivilegeApproval"/>), the attendee rows live in their own table, joined by
/// <see cref="CommitteeMeetingAttendee.CommitteeMeetingId"/>.
/// </summary>
public sealed class CommitteeMeeting : AuditableEntity
{
    public Guid CommitteeId { get; private set; }

    public DateTimeOffset ScheduledAt { get; private set; }

    public CommitteeMeetingStatus Status { get; private set; }

    public int QuorumRequired { get; private set; }

    private CommitteeMeeting()
    {
    }

    public static CommitteeMeeting Create(Guid committeeId, DateTimeOffset scheduledAt, int quorumRequired)
    {
        if (committeeId == Guid.Empty)
            throw new ArgumentException("Committee is required.", nameof(committeeId));

        if (quorumRequired < 1)
            throw new ArgumentException("Quorum required must be at least 1.", nameof(quorumRequired));

        return new CommitteeMeeting
        {
            CommitteeId = committeeId,
            ScheduledAt = scheduledAt,
            Status = CommitteeMeetingStatus.Scheduled,
            QuorumRequired = quorumRequired
        };
    }

    public void MarkHeld()
    {
        if (Status != CommitteeMeetingStatus.Scheduled)
            throw new InvalidOperationException("Only a scheduled meeting can be marked held.");

        Status = CommitteeMeetingStatus.Held;
    }

    public void Cancel()
    {
        if (Status != CommitteeMeetingStatus.Scheduled)
            throw new InvalidOperationException("Only a scheduled meeting can be cancelled.");

        Status = CommitteeMeetingStatus.Cancelled;
    }

    /// <summary>Whether quorum was actually met, given the real recorded attendee count (the caller
    /// counts the real <see cref="CommitteeMeetingAttendee"/> rows -- this never trusts a stored flag).</summary>
    public bool IsQuorumMet(int actualAttendeeCount) => actualAttendeeCount >= QuorumRequired;
}
