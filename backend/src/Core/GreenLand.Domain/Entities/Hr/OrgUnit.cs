using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One node in the org tree under a <see cref="Facility"/> — campus, building, floor, division, department,
/// section, unit, ward, or team. Modeled as a single self-referencing entity with a <see cref="Type"/> rather than
/// one table per level, since every level shares the same shape (code, name, parent, cost center).
/// </summary>
public sealed class OrgUnit : AuditableEntity
{
    public Guid FacilityId { get; private set; }

    public Guid? ParentId { get; private set; }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public OrgUnitType Type { get; private set; }

    public Guid? CostCenterId { get; private set; }

    public bool IsActive { get; private set; }

    private OrgUnit()
    {
    }

    public static OrgUnit Create(
        Guid facilityId,
        string code,
        string name,
        OrgUnitType type,
        Guid? parentId = null,
        Guid? costCenterId = null,
        string? arabicName = null)
    {
        if (facilityId == Guid.Empty)
            throw new ArgumentException("Facility is required.", nameof(facilityId));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Org unit code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Org unit name is required.", nameof(name));

        return new OrgUnit
        {
            FacilityId = facilityId,
            ParentId = parentId,
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Type = type,
            CostCenterId = costCenterId,
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            IsActive = true
        };
    }

    public void Update(string name, OrgUnitType type, Guid? costCenterId, string? arabicName)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Org unit name is required.", nameof(name));

        Name = name.Trim();
        Type = type;
        CostCenterId = costCenterId;
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
    }

    /// <summary>Cycle safety beyond "not its own parent" requires walking the tree, which needs DB access — done by the command handler before calling this.</summary>
    public void Move(Guid? newParentId)
    {
        if (newParentId == Id)
            throw new ArgumentException("An org unit cannot be its own parent.", nameof(newParentId));

        ParentId = newParentId;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
