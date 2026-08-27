using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>A GL accounting dimension for revenue/margin analysis (spec §7, §9) -- unlike
/// <see cref="CostCenter"/>, the spec doesn't describe profit centers as hierarchical, so this has
/// no parent reference.</summary>
public sealed class ProfitCenter : AuditableEntity
{
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public bool IsActive { get; private set; } = true;

    private ProfitCenter()
    {
    }

    public static ProfitCenter Create(string code, string name)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Profit center code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Profit center name is required.", nameof(name));

        return new ProfitCenter
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim()
        };
    }

    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
