using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>The Shift Marketplace (spec §42): a requester's <see cref="RequesterEntryId"/> shift changes
/// hands to <see cref="TargetEmployeeId"/>, who is always named up front rather than this modeling an open
/// "broadcast to anyone" board -- for <see cref="ShiftSwapType.Swap"/>, <see cref="TargetEntryId"/> is also
/// set (the shift the target gives up in exchange); for <see cref="ShiftSwapType.Offer"/> the requester
/// gives their shift to that specific colleague with nothing in return; for <see cref="ShiftSwapType.Pickup"/>
/// the target employee claims an already-open/unassigned entry (<see cref="RequesterEntryId"/> has no
/// prior owner). A true "post it for anyone to claim" board is a natural future refinement, not modeled
/// here. The qualification/rest/overtime validations spec §42 requires happen in the Application layer
/// against the actual Shift/Credential/Competency/Attendance data before this ever reaches
/// <see cref="ShiftSwapStatus.Approved"/> -- this entity only records the request and its decision.</summary>
public sealed class ShiftSwapRequest : AuditableEntity
{
    public ShiftSwapType Type { get; private set; }

    public Guid RequesterEmployeeId { get; private set; }

    public Guid RequesterEntryId { get; private set; }

    public Guid? TargetEmployeeId { get; private set; }

    public Guid? TargetEntryId { get; private set; }

    public string? Reason { get; private set; }

    public ShiftSwapStatus Status { get; private set; }

    public Guid? DecidedByEmployeeId { get; private set; }

    public string? DecisionComments { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    private ShiftSwapRequest()
    {
    }

    public static ShiftSwapRequest Create(
        ShiftSwapType type, Guid requesterEmployeeId, Guid requesterEntryId, Guid? targetEmployeeId, Guid? targetEntryId, string? reason)
    {
        if (requesterEmployeeId == Guid.Empty)
            throw new ArgumentException("Requester is required.", nameof(requesterEmployeeId));

        if (requesterEntryId == Guid.Empty)
            throw new ArgumentException("Requester roster entry is required.", nameof(requesterEntryId));

        if (targetEmployeeId is null)
            throw new ArgumentException("A shift marketplace request must name the target employee.", nameof(targetEmployeeId));

        if (type == ShiftSwapType.Swap && targetEntryId is null)
            throw new ArgumentException("A swap request must name the target's roster entry given up in exchange.", nameof(targetEntryId));

        return new ShiftSwapRequest
        {
            Type = type,
            RequesterEmployeeId = requesterEmployeeId,
            RequesterEntryId = requesterEntryId,
            TargetEmployeeId = targetEmployeeId,
            TargetEntryId = targetEntryId,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            Status = ShiftSwapStatus.Pending
        };
    }

    public void Approve(Guid decidedByEmployeeId, string? comments, DateTimeOffset decidedAt)
    {
        if (Status != ShiftSwapStatus.Pending)
            throw new InvalidOperationException("Only a pending swap request can be approved.");

        Status = ShiftSwapStatus.Approved;
        DecidedByEmployeeId = decidedByEmployeeId;
        DecisionComments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim();
        DecidedAt = decidedAt;
    }

    public void Reject(Guid decidedByEmployeeId, string? comments, DateTimeOffset decidedAt)
    {
        if (Status != ShiftSwapStatus.Pending)
            throw new InvalidOperationException("Only a pending swap request can be rejected.");

        Status = ShiftSwapStatus.Rejected;
        DecidedByEmployeeId = decidedByEmployeeId;
        DecisionComments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim();
        DecidedAt = decidedAt;
    }

    public void Cancel()
    {
        if (Status != ShiftSwapStatus.Pending)
            throw new InvalidOperationException("Only a pending swap request can be cancelled.");

        Status = ShiftSwapStatus.Cancelled;
    }
}
