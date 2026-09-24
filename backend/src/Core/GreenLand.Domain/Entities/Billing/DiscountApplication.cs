namespace GreenLand.Domain.Entities.Billing;

/// <summary>Whether the engine applies a <see cref="DiscountRuleSet"/> on its own whenever its conditions
/// match, or only when someone picks it for a line or invoice -- a coupon or a one-off promotion has to be
/// presented, not granted to everyone who happens to qualify.</summary>
public enum DiscountApplication
{
    Automatic = 1,
    OnRequest = 2,
}
