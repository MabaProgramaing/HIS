using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A named sales team (spec §19 Sales Representatives) a <see cref="Salesperson"/> can be
/// assigned to, for revenue rollup by team -- a second, independent grouping dimension alongside
/// <see cref="SalesTerritory"/>. Deliberately flat, not hierarchical, for the same reason Territory
/// stayed flat: spec §19 gives no sub-detail implying a team-lead/manager structure, just a bare
/// bullet listing "Sales Team" alongside "Sales Territory" with no elaboration.</summary>
public sealed class SalesTeam : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public bool IsActive { get; private set; } = true;

    private SalesTeam()
    {
    }

    public static SalesTeam Create(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Sales team code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Sales team name is required.", nameof(name));

        return new SalesTeam
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim()
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
