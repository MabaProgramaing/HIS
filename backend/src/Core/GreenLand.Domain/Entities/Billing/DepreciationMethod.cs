namespace GreenLand.Domain.Entities.Billing;

/// <summary>Only <see cref="StraightLine"/> is implemented this slice -- spec §38 also lists
/// Declining Balance, Double Declining Balance, and Units of Production, deliberately left out
/// rather than added as enum values with no working calculation behind them.</summary>
public enum DepreciationMethod
{
    StraightLine
}
