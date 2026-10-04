using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// A governed substitution relationship between two medication concepts (spec §40). Ranked so the
/// shortage and substitution screens can offer a deterministic first choice, and flagged for
/// prescriber acknowledgement where the swap crosses a therapeutic decision rather than a brand.
/// </summary>
public sealed class MedicationAlternative : AuditableEntity
{
    public Guid MedicationConceptId { get; private set; }

    public Guid AlternativeConceptId { get; private set; }

    public MedicationAlternativeType AlternativeType { get; private set; }

    /// <summary>Lower is offered first among alternatives of the same type.</summary>
    public int Rank { get; private set; }

    /// <summary>
    /// When true the substitution may not be dispensed until the prescriber acknowledges it, which
    /// is raised as a shared-platform task rather than handled by a pharmacy-local approval engine
    /// (spec §3.1, §40).
    /// </summary>
    public bool RequiresPrescriberApproval { get; private set; }

    /// <summary>
    /// How many units of the alternative correspond to one unit of what was ordered, when the
    /// equivalence is linear across the strength range (spec §40; HIS-118).
    ///
    /// <para>
    /// The <b>fallback</b>: an explicit <c>InterchangeDoseMapping</c> pair beats it, the same way a
    /// narrower substitution rule beats a broader one. Null means this relationship carries no dose
    /// guidance at all, which is the honest answer for a generic swap and a visible gap for an
    /// interchange.
    /// </para>
    /// </summary>
    public decimal? DoseConversionFactor { get; private set; }

    public string? Notes { get; private set; }

    public bool IsActive { get; private set; }

    private MedicationAlternative()
    {
    }

    public static MedicationAlternative Create(
        Guid medicationConceptId,
        Guid alternativeConceptId,
        MedicationAlternativeType alternativeType,
        int rank = 1,
        bool? requiresPrescriberApproval = null,
        string? notes = null)
    {
        if (medicationConceptId == Guid.Empty)
            throw new ArgumentException("A medication concept is required.", nameof(medicationConceptId));

        if (alternativeConceptId == Guid.Empty)
            throw new ArgumentException("An alternative medication concept is required.", nameof(alternativeConceptId));

        if (medicationConceptId == alternativeConceptId)
            throw new ArgumentException("A medication cannot be its own alternative.", nameof(alternativeConceptId));

        return new MedicationAlternative
        {
            MedicationConceptId = medicationConceptId,
            AlternativeConceptId = alternativeConceptId,
            AlternativeType = alternativeType,
            Rank = rank,
            // A therapeutic interchange changes the molecule, so it defaults to needing the
            // prescriber; a generic or brand swap does not (spec §40).
            RequiresPrescriberApproval = requiresPrescriberApproval
                ?? alternativeType is MedicationAlternativeType.TherapeuticInterchange,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            IsActive = true,
        };
    }

    /// <summary>
    /// Sets the linear equivalence, or clears it. Separate from <see cref="Update"/> because the
    /// dose mapping is the interchange protocol's business (HIS-118) and the rest of the row is the
    /// catalogue's.
    /// </summary>
    public void SetDoseConversionFactor(decimal? factor)
    {
        if (factor is <= 0)
            throw new ArgumentException("A dose conversion factor must be greater than zero.", nameof(factor));

        DoseConversionFactor = factor;
    }

    public void Update(MedicationAlternativeType alternativeType, int rank, bool requiresPrescriberApproval, string? notes)
    {
        AlternativeType = alternativeType;
        Rank = rank;
        RequiresPrescriberApproval = requiresPrescriberApproval;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
