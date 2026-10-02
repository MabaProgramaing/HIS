namespace GreenLand.Domain.Entities.Billing;

/// <summary>What sort of discount a <see cref="DiscountRuleSet"/> is (spec §42's list). Fixed/Percentage
/// are each rule's value type and Line/Item/Invoice its <see cref="DiscountStage"/>, so they are not
/// repeated here. The kind is enforced, not just a label -- a Customer discount must name its customer,
/// a Coupon can only be applied by picking it, and so on (see <see cref="DiscountRuleSet.Create"/>).</summary>
public enum DiscountKind
{
    Customer = 1,
    CustomerGroup = 2,
    Supplier = 3,
    Item = 4,

    /// <summary>Breakpoints on a line's quantity.</summary>
    Quantity = 5,

    /// <summary>Breakpoints on the invoice's amount.</summary>
    Volume = 6,

    Wholesale = 7,
    Seasonal = 8,
    Promotion = 9,
    Coupon = 10,
    Contract = 11,
}
