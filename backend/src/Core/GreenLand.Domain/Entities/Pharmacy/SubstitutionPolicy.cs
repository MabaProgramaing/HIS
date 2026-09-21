using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// What a facility allows for one kind of substitution (spec §40; HIS-097).
///
/// Three values, because two are not enough. "Allowed" and "forbidden" leave no room for the case
/// that actually dominates practice — the swap a pharmacist may make, and the prescriber has to know
/// about.
/// </summary>
public enum SubstitutionDecision
{
    /// <summary>The pharmacist may dispense it and record the reason. Nobody else is asked.</summary>
    Allowed = 1,

    /// <summary>The prescriber has to agree first. The dispense waits.</summary>
    RequiresAcknowledgement = 2,

    /// <summary>Not at this hospital. The dispense is refused however good the reason.</summary>
    Forbidden = 3,
}

/// <summary>
/// What a rule is written about (spec §40). Ordered by how specific it is: a rule about one medicine
/// beats a rule about its class, which beats the hospital's general position.
/// </summary>
public enum SubstitutionRuleScope
{
    /// <summary>Everything, unless something narrower says otherwise.</summary>
    Enterprise = 1,

    /// <summary>Every medicine in a therapeutic class.</summary>
    TherapeuticClass = 2,

    /// <summary>A curated interchange group.</summary>
    SubstitutionGroup = 3,

    /// <summary>One medication concept.</summary>
    Concept = 4,
}

/// <summary>
/// When a pharmacist may dispense something other than what was written (spec §40; HIS-097).
///
/// Before this, the answer lived on the <see cref="MedicationAlternative"/> row as a single boolean —
/// which meant a hospital could not say "generics freely, interchange never" without editing every
/// relationship. The rule is per facility, per kind of substitution, and scoped as narrowly as the
/// hospital wants to write it.
///
/// <see cref="ApprovedByUserId"/> matters more than it looks: a rule that permits substituting one
/// molecule for another is a therapeutics-committee decision, and a table that cannot say who took
/// it is a table nobody will defend at an inspection.
/// </summary>
public sealed class SubstitutionRule : AuditableEntity
{
    /// <summary>Null is the enterprise rule — the position a facility inherits until it writes its own.</summary>
    public Guid? FacilityId { get; private set; }

    /// <summary>Null applies to every kind; a value narrows the rule to generic, brand or interchange.</summary>
    public MedicationAlternativeType? AlternativeType { get; private set; }

    public SubstitutionRuleScope Scope { get; private set; }

    /// <summary>The concept, group or class the rule is about. Null for the enterprise scope.</summary>
    public Guid? ScopeEntityId { get; private set; }

    public SubstitutionDecision Decision { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    /// <summary>The last day it applies. Null is open-ended.</summary>
    public DateOnly? EffectiveTo { get; private set; }

    /// <summary>Who signed it off. A substitution policy nobody owns is not a policy.</summary>
    public Guid? ApprovedByUserId { get; private set; }

    public DateTimeOffset? ApprovedAt { get; private set; }

    public string? Notes { get; private set; }

    public bool IsActive { get; private set; }

    private SubstitutionRule()
    {
    }

    public static SubstitutionRule Create(
        SubstitutionRuleScope scope,
        SubstitutionDecision decision,
        DateOnly effectiveFrom,
        Guid? facilityId = null,
        MedicationAlternativeType? alternativeType = null,
        Guid? scopeEntityId = null,
        DateOnly? effectiveTo = null,
        string? notes = null)
    {
        if (scope is not SubstitutionRuleScope.Enterprise && scopeEntityId is null)
            throw new ArgumentException("A rule about a concept, group or class has to name it.", nameof(scopeEntityId));

        if (scope is SubstitutionRuleScope.Enterprise && scopeEntityId is not null)
            throw new ArgumentException("An enterprise rule is about everything, so it names nothing.", nameof(scopeEntityId));

        if (effectiveTo is { } end && end < effectiveFrom)
            throw new ArgumentException("A rule cannot end before it starts.", nameof(effectiveTo));

        return new SubstitutionRule
        {
            FacilityId = facilityId,
            AlternativeType = alternativeType,
            Scope = scope,
            ScopeEntityId = scopeEntityId,
            Decision = decision,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            IsActive = true,
        };
    }

    public void Approve(Guid approvedByUserId, DateTimeOffset approvedAt)
    {
        if (approvedByUserId == Guid.Empty)
            throw new ArgumentException("An approving user is required.", nameof(approvedByUserId));

        ApprovedByUserId = approvedByUserId;
        ApprovedAt = approvedAt;
    }

    public void Update(SubstitutionDecision decision, DateOnly effectiveFrom, DateOnly? effectiveTo, string? notes)
    {
        if (effectiveTo is { } end && end < effectiveFrom)
            throw new ArgumentException("A rule cannot end before it starts.", nameof(effectiveTo));

        Decision = decision;
        EffectiveFrom = effectiveFrom;
        EffectiveTo = effectiveTo;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void Deactivate() => IsActive = false;
}

public enum SubstitutionAcknowledgementStatus
{
    Pending = 1,
    Acknowledged = 2,
    Declined = 3,
}

/// <summary>
/// The prescriber's answer to "may I give this instead?" (spec §40; HIS-097).
///
/// This exists because the previous gate trusted a user id typed into the dispense request: whoever
/// held the pharmacist's permission could satisfy "requires the prescriber's agreement" by supplying
/// their own id. An agreement nobody recorded is not an agreement, so now the dispense looks for a
/// row somebody actually answered.
/// </summary>
public sealed class SubstitutionAcknowledgement : AuditableEntity
{
    public Guid PharmacyOrderId { get; private set; }

    /// <summary>What was written.</summary>
    public Guid OrderedConceptId { get; private set; }

    /// <summary>What pharmacy wants to give instead.</summary>
    public Guid ProposedConceptId { get; private set; }

    public MedicationAlternativeType AlternativeType { get; private set; }

    public Guid? ReasonItemId { get; private set; }

    public Guid RequestedByUserId { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    public SubstitutionAcknowledgementStatus Status { get; private set; }

    /// <summary>The question carried to the prescriber (spec §16), so the answer arrives somewhere.</summary>
    public Guid? PrescriberClarificationId { get; private set; }

    public Guid? DecidedByUserId { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public string? DecisionNote { get; private set; }

    public bool Allows => Status is SubstitutionAcknowledgementStatus.Acknowledged;

    private SubstitutionAcknowledgement()
    {
    }

    public static SubstitutionAcknowledgement Request(
        Guid pharmacyOrderId,
        Guid orderedConceptId,
        Guid proposedConceptId,
        MedicationAlternativeType alternativeType,
        Guid requestedByUserId,
        DateTimeOffset requestedAt,
        Guid? reasonItemId = null)
    {
        if (pharmacyOrderId == Guid.Empty)
            throw new ArgumentException("A pharmacy order is required.", nameof(pharmacyOrderId));

        if (orderedConceptId == proposedConceptId)
            throw new ArgumentException("Dispensing what was ordered is not a substitution.", nameof(proposedConceptId));

        if (requestedByUserId == Guid.Empty)
            throw new ArgumentException("A requesting pharmacist is required.", nameof(requestedByUserId));

        return new SubstitutionAcknowledgement
        {
            PharmacyOrderId = pharmacyOrderId,
            OrderedConceptId = orderedConceptId,
            ProposedConceptId = proposedConceptId,
            AlternativeType = alternativeType,
            ReasonItemId = reasonItemId,
            RequestedByUserId = requestedByUserId,
            RequestedAt = requestedAt,
            Status = SubstitutionAcknowledgementStatus.Pending,
        };
    }

    public void AttachClarification(Guid clarificationId) => PrescriberClarificationId = clarificationId;

    public void Decide(bool acknowledged, Guid decidedByUserId, DateTimeOffset decidedAt, string? note = null)
    {
        if (decidedByUserId == Guid.Empty)
            throw new ArgumentException("A deciding prescriber is required.", nameof(decidedByUserId));

        if (Status is not SubstitutionAcknowledgementStatus.Pending)
            throw new InvalidOperationException($"This request was already answered as '{Status}'.");

        // A refusal has to say why: "no" with no reason sends the pharmacist back to the same swap
        // tomorrow, and the shortage that prompted it has not gone away.
        if (!acknowledged && string.IsNullOrWhiteSpace(note))
            throw new ArgumentException("Declining a substitution requires a reason.", nameof(note));

        Status = acknowledged
            ? SubstitutionAcknowledgementStatus.Acknowledged
            : SubstitutionAcknowledgementStatus.Declined;

        DecidedByUserId = decidedByUserId;
        DecidedAt = decidedAt;
        DecisionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }
}

/// <summary>The substitution rules (spec §40; HIS-097), as pure functions.</summary>
public static class SubstitutionPolicy
{
    /// <summary>
    /// How specific a rule is. A rule about one medicine beats one about its class, which beats the
    /// hospital's general position — and a facility's rule beats the enterprise's at every scope.
    /// </summary>
    public static int Specificity(SubstitutionRuleScope scope, bool isFacilityRule) =>
        ((int)scope * 2) + (isFacilityRule ? 1 : 0);

    public static bool IsInEffect(SubstitutionRule rule, DateOnly on) =>
        rule.IsActive && rule.EffectiveFrom <= on && (rule.EffectiveTo is null || rule.EffectiveTo >= on);

    /// <summary>
    /// What the hospital says about this substitution, or null when it has written no rule that
    /// covers it — in which case the caller keeps the behaviour the alternative row already had.
    ///
    /// The fallback matters: this ships into hospitals with no rules table, and a policy that
    /// refused every substitution on the morning it deployed would be switched off by lunchtime.
    /// </summary>
    public static SubstitutionRule? Resolve(
        IEnumerable<SubstitutionRule> rules,
        MedicationAlternativeType alternativeType,
        Guid conceptId,
        Guid? substitutionGroupId,
        Guid? therapeuticClassId,
        Guid? facilityId,
        DateOnly on)
    {
        SubstitutionRule? best = null;
        var bestRank = -1;

        foreach (var rule in rules)
        {
            if (!IsInEffect(rule, on))
                continue;

            if (rule.FacilityId is { } ruleFacility && ruleFacility != facilityId)
                continue;

            if (rule.AlternativeType is { } kind && kind != alternativeType)
                continue;

            var matches = rule.Scope switch
            {
                SubstitutionRuleScope.Enterprise => true,
                SubstitutionRuleScope.Concept => rule.ScopeEntityId == conceptId,
                SubstitutionRuleScope.SubstitutionGroup => substitutionGroupId is { } g && rule.ScopeEntityId == g,
                SubstitutionRuleScope.TherapeuticClass => therapeuticClassId is { } c && rule.ScopeEntityId == c,
                _ => false,
            };

            if (!matches)
                continue;

            var rank = Specificity(rule.Scope, rule.FacilityId is not null);

            // A rule that names the kind of substitution is more specific than one that does not.
            if (rule.AlternativeType is not null)
                rank += 1;

            if (rank > bestRank)
            {
                best = rule;
                bestRank = rank;
            }
        }

        return best;
    }

    /// <summary>
    /// The decision, falling back to what the governed alternative relationship already said. This is
    /// the line that keeps a hospital with no rules table working exactly as it did before.
    /// </summary>
    public static SubstitutionDecision DecisionFor(SubstitutionRule? rule, bool alternativeRequiresApproval) =>
        rule?.Decision ?? (alternativeRequiresApproval
            ? SubstitutionDecision.RequiresAcknowledgement
            : SubstitutionDecision.Allowed);
}
