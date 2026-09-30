using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>Where a demotion proposal has got to (spec §17; HIS-123).</summary>
public enum CdsDemotionProposalStatus
{
    /// <summary>Raised from the measured evidence; nobody has decided yet.</summary>
    Proposed = 1,

    /// <summary>Accepted, and the rule was actually changed. The new CdsRule version is named on the row.</summary>
    Accepted = 2,

    /// <summary>Declined, with a reason. The rule stays as it is and the evidence stays on the record.</summary>
    Declined = 3,

    /// <summary>Withdrawn before anybody decided — usually because the evidence moved.</summary>
    Withdrawn = 4,
}

/// <summary>
/// A proposal to make one CDS rule quieter, with the evidence that produced it (spec §17; HIS-123).
///
/// <para>
/// <b>A demotion is a governed change, not a setting somebody turns down.</b> Turning a rule from
/// interruptive to passive is a patient-safety decision, so it is proposed from measured evidence,
/// decided by a person who has to give a reason either way, and — when accepted — carried out
/// through the ordinary <c>SaveCdsRuleCommand</c> path so the rule gains a new version like any
/// other change. This row is the trail: what was measured, who decided, and which rule version
/// resulted.
/// </para>
///
/// <para>
/// <b>The evidence is frozen onto the row at proposal time.</b> Counts move every time somebody
/// verifies an order, so a proposal that pointed at a live query would change its own justification
/// while a committee was reading it. The numbers here are the ones that were true when it was
/// raised, attributed to <see cref="CdsRuleVersion"/> — the catalogue version in force then, which
/// is the version the overrides were actually made against.
/// </para>
/// </summary>
public sealed class CdsDemotionProposal : AuditableEntity
{
    public CdsRuleKind Kind { get; private set; }

    /// <summary>The rule row this is about, when one was in force.</summary>
    public Guid? CdsRuleId { get; private set; }

    /// <summary>
    /// The catalogue version the measured overrides were made against. A verification recorded last
    /// month has to stay explicable against the rule as it stood last month (spec §17), so evidence
    /// is attributed to the version in force then rather than to whatever is current now.
    /// </summary>
    public int? CdsRuleVersion { get; private set; }

    /// <summary>What the rule looked like when the evidence was gathered.</summary>
    public VerificationIssueSeverity ObservedSeverity { get; private set; }

    public bool ObservedInterruptive { get; private set; }

    public DateOnly FromDate { get; private set; }

    public DateOnly ToDate { get; private set; }

    /// <summary>How many times the rule judged a verification in the window.</summary>
    public int FireCount { get; private set; }

    public int OverriddenCount { get; private set; }

    /// <summary>Overrides as a share of fires, 0–100, rounded to one place. Stored, not recomputed.</summary>
    public decimal OverrideRate { get; private set; }

    /// <summary>The share of overrides that gave the commonest coded reason, where reasons are available at all.</summary>
    public decimal? TopReasonShare { get; private set; }

    public Guid? TopReasonItemId { get; private set; }

    /// <summary>What is being proposed instead. Never louder than what is in force — that is a different conversation.</summary>
    public VerificationIssueSeverity ProposedSeverity { get; private set; }

    public bool ProposedInterruptive { get; private set; }

    public CdsDemotionProposalStatus Status { get; private set; }

    public Guid ProposedByUserId { get; private set; }

    public DateTimeOffset ProposedAt { get; private set; }

    public Guid? DecidedByUserId { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>Why it was accepted or declined. Required either way: a decision with no reason is not one.</summary>
    public string? DecisionNotes { get; private set; }

    /// <summary>The CdsRule row the acceptance produced, so the trail runs from evidence to the change itself.</summary>
    public Guid? ResultingCdsRuleId { get; private set; }

    public bool IsOpen => Status is CdsDemotionProposalStatus.Proposed;

    private CdsDemotionProposal()
    {
    }

    public static CdsDemotionProposal Raise(
        CdsRuleKind kind,
        VerificationIssueSeverity observedSeverity,
        bool observedInterruptive,
        VerificationIssueSeverity proposedSeverity,
        bool proposedInterruptive,
        DateOnly fromDate,
        DateOnly toDate,
        int fireCount,
        int overriddenCount,
        decimal overrideRate,
        Guid proposedByUserId,
        DateTimeOffset proposedAt,
        Guid? cdsRuleId = null,
        int? cdsRuleVersion = null,
        decimal? topReasonShare = null,
        Guid? topReasonItemId = null)
    {
        if (proposedByUserId == Guid.Empty)
            throw new ArgumentException("A proposal names the person who raised it.", nameof(proposedByUserId));

        if (toDate < fromDate)
            throw new ArgumentException("The end of the evidence period cannot precede its start.", nameof(toDate));

        // The one rule that keeps this feature safe: a rule nothing has fired is not a rule nobody
        // minds, it is a rule nothing has asked about yet. Proposing a demotion on no evidence is
        // exactly the harm this feature could do (spec §17).
        if (fireCount <= 0)
        {
            throw new ArgumentException(
                "A demotion cannot be proposed for a rule that has not fired: there is no evidence, which is not the same as evidence of no harm.",
                nameof(fireCount));
        }

        if (overriddenCount < 0 || overriddenCount > fireCount)
            throw new ArgumentException("Overrides cannot exceed the times the rule fired.", nameof(overriddenCount));

        // Quieter, or it is not a demotion. Raising a rule's severity is a different decision with a
        // different burden of proof, and letting it through here would launder it as fatigue work.
        if (!IsQuieter(observedSeverity, observedInterruptive, proposedSeverity, proposedInterruptive))
        {
            throw new ArgumentException(
                "A demotion proposal must make the rule quieter than it is now.",
                nameof(proposedSeverity));
        }

        return new CdsDemotionProposal
        {
            Kind = kind,
            CdsRuleId = cdsRuleId,
            CdsRuleVersion = cdsRuleVersion,
            ObservedSeverity = observedSeverity,
            ObservedInterruptive = observedInterruptive,
            ProposedSeverity = proposedSeverity,
            ProposedInterruptive = proposedInterruptive,
            FromDate = fromDate,
            ToDate = toDate,
            FireCount = fireCount,
            OverriddenCount = overriddenCount,
            OverrideRate = decimal.Round(overrideRate, 1),
            TopReasonShare = topReasonShare is { } share ? decimal.Round(share, 1) : null,
            TopReasonItemId = topReasonItemId,
            Status = CdsDemotionProposalStatus.Proposed,
            ProposedByUserId = proposedByUserId,
            ProposedAt = proposedAt,
        };
    }

    public void Accept(Guid decidedByUserId, DateTimeOffset decidedAt, Guid resultingCdsRuleId, string notes)
    {
        Decide(CdsDemotionProposalStatus.Accepted, decidedByUserId, decidedAt, notes);
        ResultingCdsRuleId = resultingCdsRuleId;
    }

    public void Decline(Guid decidedByUserId, DateTimeOffset decidedAt, string notes) =>
        Decide(CdsDemotionProposalStatus.Declined, decidedByUserId, decidedAt, notes);

    /// <summary>Withdrawn before a decision. Kept, never deleted: a proposal somebody saw is part of the trail.</summary>
    public void Withdraw(Guid withdrawnByUserId, DateTimeOffset withdrawnAt, string notes) =>
        Decide(CdsDemotionProposalStatus.Withdrawn, withdrawnByUserId, withdrawnAt, notes);

    private void Decide(CdsDemotionProposalStatus status, Guid decidedByUserId, DateTimeOffset decidedAt, string notes)
    {
        if (!IsOpen)
            throw new InvalidOperationException($"This proposal is already {Status}.");

        if (decidedByUserId == Guid.Empty)
            throw new ArgumentException("A decision names the person who made it.", nameof(decidedByUserId));

        if (string.IsNullOrWhiteSpace(notes))
            throw new ArgumentException("A decision on a safety rule is recorded with its reason.", nameof(notes));

        Status = status;
        DecidedByUserId = decidedByUserId;
        DecidedAt = decidedAt;
        DecisionNotes = notes.Trim();
    }

    /// <summary>Whether the proposed presentation is quieter than the one in force.</summary>
    public static bool IsQuieter(
        VerificationIssueSeverity from, bool fromInterruptive, VerificationIssueSeverity to, bool toInterruptive) =>
        to < from || (to == from && fromInterruptive && !toInterruptive);
}
