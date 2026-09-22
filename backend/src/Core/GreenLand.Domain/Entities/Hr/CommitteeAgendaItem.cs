using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>Where an agenda item stands at the meeting it was tabled for.</summary>
public enum CommitteeAgendaItemStatus
{
    /// <summary>Tabled and not yet reached.</summary>
    Pending = 1,

    /// <summary>A <see cref="CommitteeDecision"/> was recorded against it.</summary>
    Decided = 2,

    /// <summary>Carried to a later meeting. Distinct from a decision to defer, which is an outcome.</summary>
    Deferred = 3,

    /// <summary>Taken off the agenda before it was reached — the case was withdrawn or settled elsewhere.</summary>
    Withdrawn = 4,
}

/// <summary>
/// One thing a <see cref="CommitteeMeeting"/> is meeting about (spec §208, §6).
///
/// <para>
/// Added here rather than in the module that needed it first, because <b>every</b> committee has an
/// agenda: a credentialing committee works through privilege requests the same way a pharmacy and
/// therapeutics committee works through formulary requests. Putting it in Pharmacy would have meant
/// HR building the same table again the next time somebody ran a meeting from this system.
/// </para>
///
/// <para>
/// <see cref="CaseReferenceType"/>/<see cref="CaseReferenceId"/> is the generic-link convention
/// <see cref="CommitteeDecision"/> already uses, for the same reason: an agenda item can point at a
/// privilege request, a formulary request, or anything a later module tables, without this entity
/// growing a foreign key to every case type in the hospital.
/// </para>
/// </summary>
public sealed class CommitteeAgendaItem : AuditableEntity
{
    public Guid CommitteeMeetingId { get; private set; }

    public string CaseReferenceType { get; private set; } = null!;

    public Guid CaseReferenceId { get; private set; }

    /// <summary>What the item is called on the printed agenda. Copied, so the agenda reads after the case moves on.</summary>
    public string Title { get; private set; } = null!;

    public int DisplayOrder { get; private set; }

    public CommitteeAgendaItemStatus Status { get; private set; }

    /// <summary>The decision recorded against this item, once there is one.</summary>
    public Guid? CommitteeDecisionId { get; private set; }

    public string? Notes { get; private set; }

    private CommitteeAgendaItem()
    {
    }

    public static CommitteeAgendaItem Table(
        Guid committeeMeetingId,
        string caseReferenceType,
        Guid caseReferenceId,
        string title,
        int displayOrder = 0,
        string? notes = null)
    {
        if (committeeMeetingId == Guid.Empty)
            throw new ArgumentException("A committee meeting is required.", nameof(committeeMeetingId));

        if (string.IsNullOrWhiteSpace(caseReferenceType))
            throw new ArgumentException("A case reference type is required.", nameof(caseReferenceType));

        if (caseReferenceId == Guid.Empty)
            throw new ArgumentException("A case reference id is required.", nameof(caseReferenceId));

        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("An agenda item needs a title.", nameof(title));

        return new CommitteeAgendaItem
        {
            CommitteeMeetingId = committeeMeetingId,
            CaseReferenceType = caseReferenceType.Trim(),
            CaseReferenceId = caseReferenceId,
            Title = title.Trim(),
            DisplayOrder = displayOrder,
            Status = CommitteeAgendaItemStatus.Pending,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }

    /// <summary>
    /// Records that the committee decided this item. Refused on an item that already has a decision:
    /// a committee does not decide the same case twice at the same meeting, and a second decision
    /// would leave the first one unexplained.
    /// </summary>
    public void RecordDecision(Guid committeeDecisionId)
    {
        if (Status is CommitteeAgendaItemStatus.Decided)
            throw new InvalidOperationException("That agenda item has already been decided.");

        if (Status is CommitteeAgendaItemStatus.Withdrawn)
            throw new InvalidOperationException("A withdrawn agenda item cannot be decided.");

        if (committeeDecisionId == Guid.Empty)
            throw new ArgumentException("A decision is required.", nameof(committeeDecisionId));

        Status = CommitteeAgendaItemStatus.Decided;
        CommitteeDecisionId = committeeDecisionId;
    }

    /// <summary>Carries the item to a later meeting without deciding it.</summary>
    public void Defer(string? notes)
    {
        if (Status is CommitteeAgendaItemStatus.Decided)
            throw new InvalidOperationException("A decided agenda item cannot be deferred.");

        Status = CommitteeAgendaItemStatus.Deferred;
        Notes = string.IsNullOrWhiteSpace(notes) ? Notes : notes.Trim();
    }

    public void Withdraw(string? notes)
    {
        if (Status is CommitteeAgendaItemStatus.Decided)
            throw new InvalidOperationException("A decided agenda item cannot be withdrawn.");

        Status = CommitteeAgendaItemStatus.Withdrawn;
        Notes = string.IsNullOrWhiteSpace(notes) ? Notes : notes.Trim();
    }

    public void Reorder(int displayOrder) => DisplayOrder = displayOrder;

    public bool IsOpen => Status is CommitteeAgendaItemStatus.Pending;
}
