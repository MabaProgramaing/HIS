using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// "At this facility, this is the product we reach for" -- one row per concept and facility (spec
/// §5.2 "preferred product indicator", HIS-071). A facility that has no row falls back to the
/// product flagged <see cref="MedicationProduct.IsPreferred"/> for the enterprise. Kept as its own
/// table rather than a list on the product so the uniqueness the rule needs -- one preferred product
/// per concept per facility -- is a database constraint, not a loop in a handler.
/// </summary>
public sealed class MedicationProductFacilityPreference : AuditableEntity
{
    public Guid MedicationConceptId { get; private set; }

    public Guid FacilityId { get; private set; }

    public Guid MedicationProductId { get; private set; }

    private MedicationProductFacilityPreference()
    {
    }

    public static MedicationProductFacilityPreference Create(Guid medicationConceptId, Guid facilityId, Guid medicationProductId)
    {
        if (medicationConceptId == Guid.Empty)
            throw new ArgumentException("A medication concept is required.", nameof(medicationConceptId));

        if (facilityId == Guid.Empty)
            throw new ArgumentException("A facility is required.", nameof(facilityId));

        if (medicationProductId == Guid.Empty)
            throw new ArgumentException("A product is required.", nameof(medicationProductId));

        return new MedicationProductFacilityPreference
        {
            MedicationConceptId = medicationConceptId,
            FacilityId = facilityId,
            MedicationProductId = medicationProductId,
        };
    }

    /// <summary>Points the facility at a different product of the same concept.</summary>
    public void Prefer(Guid medicationProductId)
    {
        if (medicationProductId == Guid.Empty)
            throw new ArgumentException("A product is required.", nameof(medicationProductId));

        MedicationProductId = medicationProductId;
    }
}
