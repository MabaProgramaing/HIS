namespace GreenLand.Domain.Entities.Billing;

/// <summary>Which invoice a <see cref="DiscountRuleSet"/> can reduce: a discount given to customers, or
/// one received from suppliers. Never both -- the parties they are scoped to differ.</summary>
public enum DiscountDirection
{
    Sales = 1,
    Purchase = 2,
}
