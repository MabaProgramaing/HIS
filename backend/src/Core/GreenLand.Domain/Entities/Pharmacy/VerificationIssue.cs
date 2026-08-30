using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One structured finding raised during verification (spec §16, §17). Category and severity are
/// typed so override rates and issue mix are reportable; the detail is narrative. A high-severity
/// issue may only be overridden with a reason, and the overriding pharmacist and time are kept.
/// </summary>
public sealed class VerificationIssue : AuditableEntity
{
    public Guid PharmacyVerificationId { get; private set; }

    public VerificationIssueType IssueType { get; private set; }

    public VerificationIssueSeverity Severity { get; private set; }

    /// <summary>What was found, in the pharmacist's words.</summary>
    public string? Detail { get; private set; }

    /// <summary>The other medication involved, for interaction and duplicate-therapy findings.</summary>
    public Guid? RelatedMedicationConceptId { get; private set; }

    /// <summary>
    /// Knowledge-source identity for a machine-generated finding, so a past decision can be explained
    /// against the rule version that produced it (spec §17).
    /// </summary>
    public string? RuleSource { get; private set; }

    public string? RuleVersion { get; private set; }

    public bool IsOverridden { get; private set; }

    /// <summary>Coded override reason ("reason-alert-override" catalog, structured-data policy).</summary>
    public Guid? OverrideReasonItemId { get; private set; }

    public string? OverrideNotes { get; private set; }

    public Guid? OverriddenByUserId { get; private set; }

    public DateTimeOffset? OverriddenAt { get; private set; }

    private VerificationIssue()
    {
    }

    public static VerificationIssue Create(
        Guid pharmacyVerificationId,
        VerificationIssueType issueType,
        VerificationIssueSeverity severity,
        string? detail = null,
        Guid? relatedMedicationConceptId = null,
        string? ruleSource = null,
        string? ruleVersion = null)
    {
        if (pharmacyVerificationId == Guid.Empty)
            throw new ArgumentException("A verification is required.", nameof(pharmacyVerificationId));

        return new VerificationIssue
        {
            PharmacyVerificationId = pharmacyVerificationId,
            IssueType = issueType,
            Severity = severity,
            Detail = Trimmed(detail),
            RelatedMedicationConceptId = relatedMedicationConceptId,
            RuleSource = Trimmed(ruleSource),
            RuleVersion = Trimmed(ruleVersion),
        };
    }

    /// <summary>
    /// Records that the pharmacist proceeded despite the finding. Significant and contraindicated
    /// findings require a coded reason -- the spec asks for structured override reasons on
    /// high-severity alerts specifically (§17, §19).
    /// </summary>
    public void Override(Guid userId, DateTimeOffset at, Guid? reasonItemId, string? notes)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("An overriding user is required.", nameof(userId));

        if (RequiresOverrideReason && reasonItemId is null)
            throw new ArgumentException($"An override of a '{Severity}' finding requires a coded reason.", nameof(reasonItemId));

        IsOverridden = true;
        OverriddenByUserId = userId;
        OverriddenAt = at;
        OverrideReasonItemId = reasonItemId;
        OverrideNotes = Trimmed(notes);
    }

    public bool RequiresOverrideReason =>
        Severity is VerificationIssueSeverity.Significant or VerificationIssueSeverity.Contraindicated;

    private static string? Trimmed(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
