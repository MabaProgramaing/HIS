using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// Whether a pharmacist has to accept a received medication lot before it may be dispensed, and what
/// they must have seen to do so (spec §11; HIS-077). One row per facility, or one with no facility as
/// the enterprise default — the same shape as <see cref="LotSelectionPolicy"/> and
/// <see cref="PharmacyReservationPolicy"/>, so a facility overrides one setting without copying the
/// rest.
///
/// The scope is deliberately narrow by default. Requiring a pharmacist's signature on every carton of
/// paracetamol does not make anyone safer; it makes the queue long enough that the signature stops
/// meaning anything. Controlled and high-alert products, where a wrong product or a broken cold chain
/// does real harm, are what the built-in default covers.
/// </summary>
public sealed class PharmaceuticalAcceptancePolicy : AuditableEntity
{
    /// <summary>Null = the enterprise default, used by every facility without its own row.</summary>
    public Guid? FacilityId { get; private set; }

    public PharmaceuticalAcceptanceScope Scope { get; private set; }

    /// <summary>Require arrival-temperature evidence for products that must stay refrigerated.</summary>
    public bool RequireColdChainEvidence { get; private set; }

    /// <summary>Require a certificate of analysis to have been seen.</summary>
    public bool RequireCertificateOfAnalysis { get; private set; }

    public bool IsActive { get; private set; }

    private PharmaceuticalAcceptancePolicy()
    {
    }

    public static PharmaceuticalAcceptancePolicy Create(
        Guid? facilityId,
        PharmaceuticalAcceptanceScope scope,
        bool requireColdChainEvidence,
        bool requireCertificateOfAnalysis)
    {
        var policy = new PharmaceuticalAcceptancePolicy { FacilityId = facilityId, IsActive = true };
        policy.Update(scope, requireColdChainEvidence, requireCertificateOfAnalysis);

        return policy;
    }

    public void Update(PharmaceuticalAcceptanceScope scope, bool requireColdChainEvidence, bool requireCertificateOfAnalysis)
    {
        if (!Enum.IsDefined(scope))
            throw new ArgumentException("Unknown acceptance scope.", nameof(scope));

        Scope = scope;
        RequireColdChainEvidence = requireColdChainEvidence;
        RequireCertificateOfAnalysis = requireCertificateOfAnalysis;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>What applies when no policy row exists: controlled and high-alert lines, cold-chain evidence required, no CoA.</summary>
    public static (PharmaceuticalAcceptanceScope Scope, bool RequireColdChainEvidence, bool RequireCertificateOfAnalysis) BuiltIn =>
        (PharmaceuticalAcceptanceScope.ControlledAndHighAlert, true, false);

    /// <summary>Does a line for this medication need a pharmacist's acceptance under this policy?</summary>
    public static bool Applies(PharmaceuticalAcceptanceScope scope, bool isControlled, bool isHighAlert, bool requiresRefrigeration) =>
        scope switch
        {
            PharmaceuticalAcceptanceScope.AllMedications => true,
            PharmaceuticalAcceptanceScope.ControlledAndHighAlert => isControlled || isHighAlert,
            PharmaceuticalAcceptanceScope.ColdChain => requiresRefrigeration,
            _ => false,
        };
}
