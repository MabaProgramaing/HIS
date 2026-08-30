using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A route a <see cref="MedicationConcept"/> may be administered by (spec §5.1). Verification uses
/// this set to reject a route the product cannot be given by -- a wrong-route error is one of the
/// medication-safety checks the pharmacist review must be able to make (spec §16).
/// </summary>
public sealed class MedicationConceptRoute : AuditableEntity
{
    public Guid MedicationConceptId { get; private set; }

    /// <summary>Route ("route" catalog).</summary>
    public Guid RouteItemId { get; private set; }

    private MedicationConceptRoute()
    {
    }

    public static MedicationConceptRoute Create(Guid medicationConceptId, Guid routeItemId)
    {
        if (routeItemId == Guid.Empty)
            throw new ArgumentException("A route is required.", nameof(routeItemId));

        return new MedicationConceptRoute
        {
            MedicationConceptId = medicationConceptId,
            RouteItemId = routeItemId,
        };
    }
}
