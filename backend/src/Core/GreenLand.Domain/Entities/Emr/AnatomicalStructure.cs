using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Emr;

/// <summary>
/// A fixed, seeded catalog entry (e.g. "knee", "liver"), not created through the API — same
/// pattern as Permission. The anatomical concept layer of the three-layer separation required by
/// spec §16; see PHASE_4_ANATOMICAL_MAPPING_BLUEPRINT.md §2.
/// </summary>
public sealed class AnatomicalStructure : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string DisplayName { get; private set; } = null!;

    public AnatomicalSystem AnatomicalSystem { get; private set; }

    public AnatomicalRegion AnatomicalRegion { get; private set; }

    public bool SupportsLaterality { get; private set; }

    public Guid? ParentStructureId { get; private set; }

    public bool IsActive { get; private set; }

    private AnatomicalStructure()
    {
    }

    public static AnatomicalStructure Create(
        string code,
        string displayName,
        AnatomicalSystem anatomicalSystem,
        AnatomicalRegion anatomicalRegion,
        bool supportsLaterality,
        Guid? parentStructureId = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Structure code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Display name is required.", nameof(displayName));

        return new AnatomicalStructure
        {
            Code = code.Trim().ToLowerInvariant(),
            DisplayName = displayName.Trim(),
            AnatomicalSystem = anatomicalSystem,
            AnatomicalRegion = anatomicalRegion,
            SupportsLaterality = supportsLaterality,
            ParentStructureId = parentStructureId,
            IsActive = true,
        };
    }
}
