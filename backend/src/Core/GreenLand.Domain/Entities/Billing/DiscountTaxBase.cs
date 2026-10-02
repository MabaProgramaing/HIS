namespace GreenLand.Domain.Entities.Billing;

/// <summary>Whether tax is charged on the amount after discounts (the usual case) or on the undiscounted
/// gross, as some tax legislation requires (spec §43 Tax-before-discount / Tax-after-discount).</summary>
public enum DiscountTaxBase
{
    AfterDiscount = 1,
    BeforeDiscount = 2,
}
