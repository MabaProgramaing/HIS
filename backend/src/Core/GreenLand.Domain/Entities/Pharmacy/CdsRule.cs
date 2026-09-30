using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// The kinds of check a pharmacist is interrupted by (spec §17; HIS-087). The list is pharmacy's
/// vocabulary for governing <em>presentation</em> -- how loud each kind of finding is here -- not a
/// second knowledge base: the clinical content stays the EMR's.
/// </summary>
public enum CdsRuleKind
{
    Allergy = 1,
    Interaction = 2,
    DuplicateTherapy = 3,
    DoseRange = 4,
    Renal = 5,
    Age = 6,
    Pregnancy = 7,
    Route = 8,
    Monitoring = 9,
    Formulary = 10,
    Controlled = 11,
    LookAlike = 12,
}

/// <summary>
/// Whether the knowledge source answered (spec §17 "degraded safety status"; HIS-087).
/// </summary>
public enum CdsKnowledgeSourceStatus
{
    /// <summary>It answered, and what it said is what the pharmacist saw.</summary>
    Available = 1,

    /// <summary>It refused or failed. The verification is degraded, never silently clean.</summary>
    Unavailable = 2,

    /// <summary>It did not answer in time. Degraded for the same reason and recorded separately.</summary>
    TimedOut = 3,
}

/// <summary>
/// How one kind of decision-support finding is presented here (spec §17; HIS-087).
///
/// The clinical content -- which interaction matters, at what dose -- belongs to the EMR's knowledge
/// base and is explicitly not authored here. What a hospital's pharmacy owns is the presentation:
/// how severe this kind of finding is treated as, and whether it stops a pharmacist or merely
/// informs them. Those two are the difference between a system people read and a system people
/// click through, and they are a local decision.
///
/// Versioned rather than edited in place, exactly like a formulary entry: a verification recorded
/// last month must be explicable against the rule as it stood last month, not as it stands now.
/// </summary>
public sealed class CdsRule : AuditableEntity
{
    /// <summary>
    /// What each kind is treated as when nobody has configured anything. Allergy and interaction
    /// interrupt because those are the two that kill people; the rest inform. A hospital that
    /// disagrees changes it, which is the point of the catalogue.
    /// </summary>
    public static (VerificationIssueSeverity Severity, bool IsInterruptive) BuiltIn(CdsRuleKind kind) => kind switch
    {
        CdsRuleKind.Allergy => (VerificationIssueSeverity.Contraindicated, true),
        CdsRuleKind.Interaction => (VerificationIssueSeverity.Significant, true),
        CdsRuleKind.DuplicateTherapy => (VerificationIssueSeverity.Significant, true),
        CdsRuleKind.DoseRange => (VerificationIssueSeverity.Significant, true),
        CdsRuleKind.Renal => (VerificationIssueSeverity.Monitor, false),
        CdsRuleKind.Age => (VerificationIssueSeverity.Monitor, false),
        CdsRuleKind.Pregnancy => (VerificationIssueSeverity.Significant, true),
        CdsRuleKind.Route => (VerificationIssueSeverity.Monitor, false),
        CdsRuleKind.Monitoring => (VerificationIssueSeverity.Monitor, false),
        CdsRuleKind.Formulary => (VerificationIssueSeverity.Informational, false),
        CdsRuleKind.Controlled => (VerificationIssueSeverity.Informational, false),
        CdsRuleKind.LookAlike => (VerificationIssueSeverity.Monitor, false),
        _ => (VerificationIssueSeverity.Informational, false),
    };

    /// <summary>Null = the enterprise default.</summary>
    public Guid? FacilityId { get; private set; }

    public CdsRuleKind Kind { get; private set; }

    public VerificationIssueSeverity Severity { get; private set; }

    /// <summary>
    /// Whether a finding of this kind stops the pharmacist or sits beside the order. Interruptiveness
    /// is rationed on purpose: a screen that interrupts for everything is a screen nobody reads.
    /// </summary>
    public bool IsInterruptive { get; private set; }

    /// <summary>Rises by one each time the rule is superseded, and is stamped on every verification it judged.</summary>
    public int Version { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    /// <summary>Which knowledge base the findings of this kind come from, e.g. <c>EMR-CDS</c>.</summary>
    public string Source { get; private set; } = null!;

    public bool IsActive { get; private set; }

    public string? Notes { get; private set; }

    private CdsRule()
    {
    }

    public static CdsRule Create(
        CdsRuleKind kind,
        VerificationIssueSeverity severity,
        bool isInterruptive,
        DateOnly effectiveFrom,
        string source,
        Guid? facilityId = null,
        int version = 1,
        DateOnly? effectiveTo = null,
        string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("A knowledge source is required.", nameof(source));

        if (version < 1)
            throw new ArgumentException("Rule versions start at one.", nameof(version));

        if (effectiveTo is { } to && to < effectiveFrom)
            throw new ArgumentException("A rule cannot end before it starts.", nameof(effectiveTo));

        return new CdsRule
        {
            FacilityId = facilityId,
            Kind = kind,
            Severity = severity,
            IsInterruptive = isInterruptive,
            Version = version,
            EffectiveFrom = effectiveFrom,
            EffectiveTo = effectiveTo,
            Source = source.Trim(),
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            IsActive = true,
        };
    }

    /// <summary>
    /// Closes this rule and returns its successor, one version on. The same shape a formulary entry
    /// uses, for the same reason: the old row stays readable so a past decision stays explicable.
    /// </summary>
    public CdsRule SupersedeWith(
        VerificationIssueSeverity severity, bool isInterruptive, DateOnly effectiveFrom, string? notes = null)
    {
        if (effectiveFrom <= EffectiveFrom)
            throw new InvalidOperationException("A successor rule starts after the one it replaces.");

        EffectiveTo = effectiveFrom.AddDays(-1);

        return new CdsRule
        {
            FacilityId = FacilityId,
            Kind = Kind,
            Severity = severity,
            IsInterruptive = isInterruptive,
            Version = Version + 1,
            EffectiveFrom = effectiveFrom,
            Source = Source,
            Notes = string.IsNullOrWhiteSpace(notes) ? Notes : notes.Trim(),
            IsActive = true,
        };
    }

    public void Deactivate() => IsActive = false;

    public bool IsInForce(DateOnly on) =>
        IsActive && EffectiveFrom <= on && (EffectiveTo is not { } to || to >= on);
}

/// <summary>
/// One rule as it judged one verification (spec §17; HIS-087).
///
/// Written at the moment of the signature, with the rule's version and the knowledge source's, so
/// "why did the pharmacist see that, and why did they see it as severe" is answerable a year later
/// without reconstructing what the catalogue said then. A verification that evaluated nothing --
/// because the source was down -- records that too, which is what makes a degraded check visible
/// rather than indistinguishable from a clean one.
/// </summary>
public sealed class VerificationRuleEvaluation : AuditableEntity
{
    public Guid PharmacyVerificationId { get; private set; }

    /// <summary>The catalogue row that governed the presentation, when one was in force.</summary>
    public Guid? CdsRuleId { get; private set; }

    public CdsRuleKind Kind { get; private set; }

    /// <summary>The knowledge base the finding came from.</summary>
    public string RuleSource { get; private set; } = null!;

    /// <summary>The clinical rule's own version, as the source reported it.</summary>
    public string? RuleVersion { get; private set; }

    /// <summary>The catalogue version that decided how loudly it was shown.</summary>
    public int? CdsRuleVersion { get; private set; }

    public VerificationIssueSeverity Severity { get; private set; }

    public bool WasInterruptive { get; private set; }

    public bool WasOverridden { get; private set; }

    private VerificationRuleEvaluation()
    {
    }

    public static VerificationRuleEvaluation Create(
        Guid pharmacyVerificationId,
        CdsRuleKind kind,
        string ruleSource,
        VerificationIssueSeverity severity,
        bool wasInterruptive,
        bool wasOverridden = false,
        Guid? cdsRuleId = null,
        int? cdsRuleVersion = null,
        string? ruleVersion = null)
    {
        if (pharmacyVerificationId == Guid.Empty)
            throw new ArgumentException("A verification is required.", nameof(pharmacyVerificationId));

        if (string.IsNullOrWhiteSpace(ruleSource))
            throw new ArgumentException("A knowledge source is required.", nameof(ruleSource));

        return new VerificationRuleEvaluation
        {
            PharmacyVerificationId = pharmacyVerificationId,
            CdsRuleId = cdsRuleId,
            Kind = kind,
            RuleSource = ruleSource.Trim(),
            RuleVersion = string.IsNullOrWhiteSpace(ruleVersion) ? null : ruleVersion.Trim(),
            CdsRuleVersion = cdsRuleVersion,
            Severity = severity,
            WasInterruptive = wasInterruptive,
            WasOverridden = wasOverridden,
        };
    }
}
