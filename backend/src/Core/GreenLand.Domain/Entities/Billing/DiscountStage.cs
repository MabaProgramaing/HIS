namespace GreenLand.Domain.Entities.Billing;

/// <summary>The steps of spec §43's calculation order. Each stage takes at most one discount per line and
/// works on what the earlier stages left, so the configured order (<see cref="DiscountCalculationPolicy"/>)
/// changes the result whenever more than one stage applies.</summary>
public enum DiscountStage
{
    /// <summary>A discount on the line as keyed: a manual one, or a rule for any line meeting its conditions.</summary>
    Line = 1,

    /// <summary>A discount attached to the item or its category.</summary>
    Item = 2,

    /// <summary>A discount on the invoice as a whole, shared across its lines in proportion to their amounts.</summary>
    Invoice = 3,
}
