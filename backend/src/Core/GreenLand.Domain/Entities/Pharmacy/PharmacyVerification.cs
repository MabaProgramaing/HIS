using GreenLand.Domain.Common;
using GreenLand.Domain.Events.Pharmacy;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A pharmacist's clinical review of one version of an order (spec §16). Append-only: a re-review
/// after an amendment writes a new record rather than editing the old one, so the reasoning that was
/// applied at the time a dose left the shelf stays on file.
/// </summary>
public sealed class PharmacyVerification : AuditableEntity
{
    public Guid PharmacyOrderId { get; private set; }

    /// <summary>The order version this review covered. An amendment invalidates the verification (spec §15).</summary>
    public int OrderVersion { get; private set; }

    public Guid PharmacistUserId { get; private set; }

    public VerificationOutcome Outcome { get; private set; }

    public DateTimeOffset VerifiedAt { get; private set; }

    /// <summary>Pharmacist narrative -- genuine clinical prose; the structured findings are the issues.</summary>
    public string? Notes { get; private set; }

    /// <summary>
    /// Set when the safety checks ran against an unavailable knowledge source. The spec forbids
    /// implying checks succeeded when they could not run (§17), so this is surfaced rather than
    /// silently ignored.
    /// </summary>
    public bool DecisionSupportDegraded { get; private set; }

    /// <summary>
    /// Why the safety checks were degraded, when they were (spec §17; HIS-087) -- the source refused,
    /// or did not answer in time. Kept because "degraded" on its own tells a reviewer nothing about
    /// whether to re-check the order.
    /// </summary>
    public string? DegradedReason { get; private set; }

    /// <summary>
    /// The knowledge base's own version at the moment of the signature. Without it, a past decision
    /// can be explained against today's rules and nobody notices the rules moved.
    /// </summary>
    public string? KnowledgeSourceVersion { get; private set; }

    private readonly List<VerificationRuleEvaluation> _ruleEvaluations = [];

    /// <summary>Read-side navigation; evaluations are written alongside the verification.</summary>
    public IReadOnlyCollection<VerificationRuleEvaluation> RuleEvaluations => _ruleEvaluations.AsReadOnly();

    private readonly List<VerificationIssue> _issues = [];

    /// <summary>Read-side navigation; issues are written by the application layer alongside the verification.</summary>
    public IReadOnlyCollection<VerificationIssue> Issues => _issues.AsReadOnly();

    private PharmacyVerification()
    {
    }

    public static PharmacyVerification Create(
        Guid pharmacyOrderId,
        int orderVersion,
        Guid pharmacistUserId,
        VerificationOutcome outcome,
        DateTimeOffset verifiedAt,
        string? notes = null,
        bool decisionSupportDegraded = false,
        string? degradedReason = null,
        string? knowledgeSourceVersion = null)
    {
        if (pharmacyOrderId == Guid.Empty)
            throw new ArgumentException("A pharmacy order is required.", nameof(pharmacyOrderId));

        if (pharmacistUserId == Guid.Empty)
            throw new ArgumentException("A verifying pharmacist is required.", nameof(pharmacistUserId));

        if (orderVersion < 1)
            throw new ArgumentException("Order version must be at least 1.", nameof(orderVersion));

        // "Not verified" is a clinical rejection and has to say why, or the prescriber has nothing
        // to act on (spec §16).
        if (outcome is VerificationOutcome.NotVerified && string.IsNullOrWhiteSpace(notes))
            throw new ArgumentException("A rejected verification requires a reason.", nameof(notes));

        return new PharmacyVerification
        {
            PharmacyOrderId = pharmacyOrderId,
            OrderVersion = orderVersion,
            PharmacistUserId = pharmacistUserId,
            Outcome = outcome,
            VerifiedAt = verifiedAt,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            DecisionSupportDegraded = decisionSupportDegraded,
            DegradedReason = decisionSupportDegraded && !string.IsNullOrWhiteSpace(degradedReason)
                ? degradedReason.Trim()
                : null,
            KnowledgeSourceVersion = string.IsNullOrWhiteSpace(knowledgeSourceVersion) ? null : knowledgeSourceVersion.Trim(),
        };
    }

    /// <summary>Whether this outcome clears the order to be prepared and dispensed (spec §16, §24).</summary>
    public bool ClearsForDispensing =>
        Outcome is VerificationOutcome.Verified or VerificationOutcome.VerifiedWithIntervention;

    /// <summary>
    /// Announces the decision on the integration boundary (spec §49.2). Raised by the application
    /// layer, which knows the patient the order belongs to.
    /// </summary>
    public void RaiseVerified(Guid patientId) =>
        AddDomainEvent(new PharmacyOrderVerifiedDomainEvent(
            Id, PharmacyOrderId, patientId, OrderVersion, Outcome.ToString(), ClearsForDispensing));
}
