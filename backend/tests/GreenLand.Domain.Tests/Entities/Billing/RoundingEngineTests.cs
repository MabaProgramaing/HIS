using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

/// <summary>Spec §94: every rounding step is a configured rule, and the defaults reproduce the old figures.</summary>
public class RoundingEngineTests
{
    private static readonly DiscountParty Party = new(DiscountDirection.Sales, new DateOnly(2026, 3, 10), Guid.NewGuid());

    [Theory]
    [InlineData(RoundingMethod.HalfEven, 2.125, 2.12)]
    [InlineData(RoundingMethod.HalfAwayFromZero, 2.125, 2.13)]
    [InlineData(RoundingMethod.TowardZero, 2.129, 2.12)]
    [InlineData(RoundingMethod.AwayFromZero, 2.121, 2.13)]
    [InlineData(RoundingMethod.AwayFromZero, -2.121, -2.13)]
    public void Rule_RoundsByItsMethod(RoundingMethod method, double value, double expected) =>
        Assert.Equal((decimal)expected, new RoundingRule(2, method).Round((decimal)value));

    [Fact]
    public void Defaults_MatchWhatPricingAlwaysDid()
    {
        // 3 x 0.33335 = 1.00005: half-to-even at 4 decimals, as Math.Round(x, 4) did.
        var line = new InvoiceLineDraft(null, "Service", 3m, 0.33335m) { Tax = InvoiceLineTax.ForCode(Guid.NewGuid(), 15m) };

        var priced = Assert.Single(InvoicePricing.Calculate([line], Party, InvoiceDiscountTerms.None));

        Assert.Equal(Math.Round(3m * 0.33335m, 4), priced.Gross);
        Assert.Equal(Math.Round(priced.Net * 15m / 100m, 4), priced.Tax);
    }

    [Fact]
    public void ConfiguredRules_DrivePriceDiscountAndTax()
    {
        var rules = RoundingRules.Default with
        {
            Price = new RoundingRule(2, RoundingMethod.HalfAwayFromZero),
            Line = new RoundingRule(2, RoundingMethod.TowardZero),
            Tax = new RoundingRule(2, RoundingMethod.HalfAwayFromZero),
        };
        var line = new InvoiceLineDraft(null, "Service", 3m, 10.335m)
        {
            DiscountType = InvoiceDiscountType.Percentage, DiscountValue = 3m, Tax = InvoiceLineTax.ForCode(Guid.NewGuid(), 15m),
        };

        var priced = Assert.Single(InvoicePricing.Calculate([line], Party, new InvoiceDiscountTerms { Rounding = rules }));

        Assert.Equal(31.01m, priced.Gross); // 31.005 half away from zero
        Assert.Equal(0.93m, priced.LineDiscount); // 0.9303 truncated
        Assert.Equal(30.08m, priced.Net);
        Assert.Equal(4.51m, priced.Tax); // 4.512 -> 4.51
    }

    [Fact]
    public void InvoiceRule_SharesTheInvoiceDiscountAndStillAddsUp()
    {
        var rules = RoundingRules.Default with { Invoice = new RoundingRule(2, RoundingMethod.HalfEven) };
        InvoiceLineDraft Line() => new(null, "Service", 1m, 100m);

        var priced = InvoicePricing.Calculate(
            [Line(), Line(), Line()], Party,
            new InvoiceDiscountTerms { Rounding = rules, DiscountType = InvoiceDiscountType.FixedAmount, DiscountValue = 10m });

        Assert.All(priced, p => Assert.Equal(decimal.Round(p.InvoiceDiscount, 2), p.InvoiceDiscount));
        Assert.Equal(10m, priced.Sum(p => p.InvoiceDiscount));
    }

    [Fact]
    public void TaxTransaction_RoundsTheSameWayAsTheLine()
    {
        var rule = new RoundingRule(2, RoundingMethod.HalfAwayFromZero);
        var tax = InvoiceLineTax.ForCode(Guid.NewGuid(), 15m);

        var component = Assert.Single(tax.Apply(10.03m, rule));
        var transaction = TaxTransaction.Create(
            component.TaxCodeId, TaxDirection.Output, new DateOnly(2026, 3, 10), 10.03m, 15m, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, rule);

        Assert.Equal(1.50m, component.TaxAmount); // 1.5045
        Assert.Equal(component.TaxAmount, transaction.TaxAmount);
    }

    [Fact]
    public void Policy_RejectsMoreDecimalsThanMoneyIsStoredAt()
    {
        var tooFine = RoundingRules.Default with { Tax = new RoundingRule(5, RoundingMethod.HalfEven) };

        Assert.Throws<ArgumentOutOfRangeException>(() => RoundingPolicy.Create(tooFine));
        Assert.Equal(RoundingRules.Default, RoundingPolicy.Create(RoundingRules.Default).ToRules());
    }

    [Fact]
    public void CurrencyConversion_UsesTheCurrencyPrecision()
    {
        Assert.Equal(1.13m, RoundingRules.Default.ToCurrency(1.125m, 2));
        Assert.Equal(1.12m, (RoundingRules.Default with { CurrencyMethod = RoundingMethod.HalfEven }).ToCurrency(1.125m, 2));
    }
}
