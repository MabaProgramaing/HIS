namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// How interruptive an issue is (spec §17). Severity drives whether an override needs a reason, so
/// it is graded rather than a bare "warning" boolean -- alert fatigue is a stated design concern.
/// </summary>
public enum VerificationIssueSeverity
{
    Informational = 1,
    Monitor = 2,
    Significant = 3,
    Contraindicated = 4,
}
