using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>A financial cost center within a <see cref="Facility"/>, used by payroll and workforce budgeting independently of the org chart.</summary>
public sealed class CostCenter : AuditableEntity
{
    public Guid FacilityId { get; private set; }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string? ArabicName { get; private set; }

    public bool IsActive { get; private set; }

    private CostCenter()
    {
    }

    public static CostCenter Create(Guid facilityId, string code, string name, string? arabicName = null)
    {
        if (facilityId == Guid.Empty)
            throw new ArgumentException("Facility is required.", nameof(facilityId));

        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Cost center code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Cost center name is required.", nameof(name));

        return new CostCenter
        {
            FacilityId = facilityId,
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim(),
            IsActive = true
        };
    }

    public void Update(string name, string? arabicName)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Cost center name is required.", nameof(name));

        Name = name.Trim();
        ArabicName = string.IsNullOrWhiteSpace(arabicName) ? null : arabicName.Trim();
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
