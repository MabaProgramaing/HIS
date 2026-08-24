using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>An append-only record of one change made to a <see cref="RosterEntry"/> after its
/// <see cref="RosterPeriod"/> was already published (spec §41: "Track all changes after publishing").
/// Never written for edits made while the period is still Draft/Review/Approval -- only once it's live.</summary>
public sealed class RosterEntryChangeLog : AuditableEntity
{
    public Guid RosterEntryId { get; private set; }

    public Guid? PreviousEmployeeId { get; private set; }

    public Guid? NewEmployeeId { get; private set; }

    public string? ChangeReason { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    private RosterEntryChangeLog()
    {
    }

    public static RosterEntryChangeLog Create(
        Guid rosterEntryId, Guid? previousEmployeeId, Guid? newEmployeeId, string? changeReason, DateTimeOffset changedAt)
    {
        if (rosterEntryId == Guid.Empty)
            throw new ArgumentException("Roster entry is required.", nameof(rosterEntryId));

        return new RosterEntryChangeLog
        {
            RosterEntryId = rosterEntryId,
            PreviousEmployeeId = previousEmployeeId,
            NewEmployeeId = newEmployeeId,
            ChangeReason = string.IsNullOrWhiteSpace(changeReason) ? null : changeReason.Trim(),
            ChangedAt = changedAt
        };
    }
}
