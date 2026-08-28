using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A named sales territory (spec §19 Sales Representatives) a <see cref="Salesperson"/>
/// can be assigned to, for revenue rollup by territory. Deliberately flat, not hierarchical --
/// unlike <see cref="CostCenter"/>, nothing in spec §19's own description of Sales Territory implies
/// a parent/child structure, so this stays the simplest version that's still real. Sales Team (§19's
/// other listed dimension) is a documented follow-up, not built this slice.</summary>
public sealed class SalesTerritory : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public bool IsActive { get; private set; } = true;

    private SalesTerritory()
    {
    }

    public static SalesTerritory Create(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Sales territory code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Sales territory name is required.", nameof(name));

        return new SalesTerritory
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim()
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
