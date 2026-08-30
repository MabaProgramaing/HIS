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

    /// <summary>Who currently heads this unit (P1 gap-analysis finding: no such concept existed at all)
    /// -- a single, always-current field rather than a separate "acting" variant, since "acting" and
    /// "permanent" both answer the same real question ("who do I report to as this unit's head right
    /// now") and modeling them as two competing fields would just create ambiguity about which one is
    /// authoritative. Set via <see cref="SetHead"/>/<see cref="ClearHead"/>, not tracked historically here
    /// -- see those methods' own doc comments for why.</summary>
    public Guid? HeadEmployeeId { get; private set; }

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

    /// <summary>Assigns (or reassigns) this unit's head. The handler validates the employee exists;
    /// this method only guards against an empty id.</summary>
    public void SetHead(Guid employeeId)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        HeadEmployeeId = employeeId;
    }

    public void ClearHead() => HeadEmployeeId = null;
}
