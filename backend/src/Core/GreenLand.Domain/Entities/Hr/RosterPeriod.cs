using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One scheduling period for an org unit (spec §37, §41) -- the container <see cref="RosterEntry"/>
/// rows and <see cref="RosterConflict"/> findings hang off. Runs the spec's exact 7-state lifecycle;
/// <see cref="MarkModified"/> is called by whatever handler edits an entry after the period has already
/// been published, so "track all changes after publishing" is satisfied by the status itself dropping out
/// of Published rather than a silent in-place edit.</summary>
public sealed class RosterPeriod : AuditableEntity
{
    public Guid OrgUnitId { get; private set; }

    public DateOnly PeriodStart { get; private set; }

    public DateOnly PeriodEnd { get; private set; }

    public RosterPeriodStatus Status { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public DateTimeOffset? LockedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    private RosterPeriod()
    {
    }

    public static RosterPeriod Create(Guid orgUnitId, DateOnly periodStart, DateOnly periodEnd)
    {
        if (orgUnitId == Guid.Empty)
            throw new ArgumentException("Org unit is required.", nameof(orgUnitId));

        if (periodEnd < periodStart)
            throw new ArgumentException("Period end cannot be before period start.", nameof(periodEnd));

        return new RosterPeriod
        {
            OrgUnitId = orgUnitId,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            Status = RosterPeriodStatus.Draft
        };
    }

    public void SubmitForReview()
    {
        if (Status != RosterPeriodStatus.Draft)
            throw new InvalidOperationException("Only a draft roster can be submitted for review.");

        Status = RosterPeriodStatus.Review;
    }

    public void SubmitForApproval()
    {
        if (Status != RosterPeriodStatus.Review)
            throw new InvalidOperationException("Only a roster under review can be submitted for approval.");

        Status = RosterPeriodStatus.Approval;
    }

    public void SendBackToDraft()
    {
        if (Status is not (RosterPeriodStatus.Review or RosterPeriodStatus.Approval))
            throw new InvalidOperationException("Only a roster under review or approval can be sent back to draft.");

        Status = RosterPeriodStatus.Draft;
    }

    public void Publish(DateTimeOffset publishedAt)
    {
        if (Status is not (RosterPeriodStatus.Approval or RosterPeriodStatus.Modified))
            throw new InvalidOperationException("Only a roster pending approval or with pending modifications can be published.");

        Status = RosterPeriodStatus.Published;
        PublishedAt = publishedAt;
    }

    public void MarkModified()
    {
        if (Status != RosterPeriodStatus.Published)
            throw new InvalidOperationException("Only a published roster can be marked modified.");

        Status = RosterPeriodStatus.Modified;
    }

    public void Lock(DateTimeOffset lockedAt)
    {
        if (Status is not (RosterPeriodStatus.Published or RosterPeriodStatus.Modified))
            throw new InvalidOperationException("Only a published roster can be locked.");

        Status = RosterPeriodStatus.Locked;
        LockedAt = lockedAt;
    }

    public void Close(DateTimeOffset closedAt)
    {
        if (Status != RosterPeriodStatus.Locked)
            throw new InvalidOperationException("Only a locked roster can be closed.");

        Status = RosterPeriodStatus.Closed;
        ClosedAt = closedAt;
    }
}
