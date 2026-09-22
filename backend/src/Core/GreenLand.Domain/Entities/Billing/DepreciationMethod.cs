namespace GreenLand.Domain.Entities.Billing;

/// <summary>How an asset's depreciable amount (cost less residual value) is spread over its life (spec §38).</summary>
public enum DepreciationMethod
{
    /// <summary>The same amount every month.</summary>
    StraightLine,

    /// <summary>A fixed 150% of the straight-line rate applied to the remaining book value: heavier early, lighter later.</summary>
    DecliningBalance,

    /// <summary>A fixed 200% of the straight-line rate applied to the remaining book value.</summary>
    DoubleDecliningBalance,

    /// <summary>In proportion to how much the asset was used in the period against the total it is expected to give.</summary>
    UnitsOfProduction,
}

public static class DepreciationMethodExtensions
{
    /// <summary>The multiple of the straight-line rate a declining-balance method applies; null for the other methods.</summary>
    public static decimal? DecliningFactor(this DepreciationMethod method) => method switch
    {
        DepreciationMethod.DecliningBalance => 1.5m,
        DepreciationMethod.DoubleDecliningBalance => 2m,
        _ => null,
    };
}
