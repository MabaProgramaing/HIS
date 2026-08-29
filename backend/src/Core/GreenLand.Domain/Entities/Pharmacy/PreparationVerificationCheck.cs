using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Pharmacy;

/// <summary>
/// One dimension of the independent double check on a preparation (spec §35: drug, dose, patient,
/// diluent, concentration and calculated volume).
///
/// Recording them individually rather than as a single "checked" flag is the point: a checker who
/// confirms six named things has done six checks, and afterwards it is visible which ones they
/// confirmed. Written at release, by the checker, who is never the preparer.
/// </summary>
public sealed class PreparationVerificationCheck : AuditableEntity
{
    public Guid CompoundedPreparationId { get; private set; }

    public PreparationCheckDimension Dimension { get; private set; }

    public Guid CheckedByUserId { get; private set; }

    public DateTimeOffset CheckedAt { get; private set; }

    public string? Notes { get; private set; }

    private PreparationVerificationCheck()
    {
    }

    public static PreparationVerificationCheck Create(
        Guid compoundedPreparationId,
        PreparationCheckDimension dimension,
        Guid checkedByUserId,
        DateTimeOffset checkedAt,
        string? notes = null)
    {
        if (compoundedPreparationId == Guid.Empty)
            throw new ArgumentException("A preparation is required.", nameof(compoundedPreparationId));

        if (checkedByUserId == Guid.Empty)
            throw new ArgumentException("A checking pharmacist is required.", nameof(checkedByUserId));

        return new PreparationVerificationCheck
        {
            CompoundedPreparationId = compoundedPreparationId,
            Dimension = dimension,
            CheckedByUserId = checkedByUserId,
            CheckedAt = checkedAt,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
        };
    }
}
