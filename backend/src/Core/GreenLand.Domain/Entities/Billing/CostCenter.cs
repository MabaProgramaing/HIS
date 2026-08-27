using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A GL accounting dimension for cost allocation/analysis (spec §7-8), hierarchical via
/// <see cref="ParentCostCenterId"/>. Deliberately separate from HR's own <c>CostCenter</c> (which is
/// Facility-scoped, payroll-specific) rather than reused: this codebase keeps each module's domain
/// entities independent of one another (no module references another module's domain types), and a
/// GL dimension needs to be usable by any module's journal entries, not just payroll's.</summary>
public sealed class CostCenter : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public Guid? ParentCostCenterId { get; private set; }

    public bool IsActive { get; private set; } = true;

    private CostCenter()
    {
    }

    public static CostCenter Create(string code, string name, Guid? parentCostCenterId = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Cost center code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Cost center name is required.", nameof(name));

        return new CostCenter
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            ParentCostCenterId = parentCostCenterId
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
