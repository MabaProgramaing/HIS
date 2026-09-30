using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

/// <summary>Spec §42-43: the Discount Engine's calculation order, tax base, breakpoints and precedence.</summary>
public class DiscountEngineTests
{
    private static readonly DateOnly InvoiceDate = new(2026, 3, 10);
    private static readonly Guid CustomerId = Guid.NewGuid();

    private static DiscountParty Party(Guid? customerId = null, Guid? customerGroupId = null) =>
        new(DiscountDirection.Sales, InvoiceDate, customerId ?? CustomerId, customerGroupId);

    private static DiscountRuleSet RuleSet(
        string code,
        DiscountKind kind = DiscountKind.Seasonal,
        DiscountApplication application = DiscountApplication.Automatic,
        Guid? customerId = null,
        Guid? customerGroupId = null,
        DateOnly? from = null,
        DateOnly? to = null) =>
        DiscountRuleSet.Create(
            code, $"{code} discount", null, kind, DiscountDirection.Sales, application,
            from ?? new DateOnly(2026, 1, 1), to ?? new DateOnly(2026, 12, 31), customerId, customerGroupId);

    private static InvoiceLineDraft Line(decimal quantity, decimal unitPrice, Guid? itemId = null, Guid? categoryId = null) =>
        new(itemId, itemId is null ? "Service" : null, quantity, unitPrice) { ItemCategoryId = categoryId };

    private static IReadOnlyList<InvoiceLinePricing> Price(IReadOnlyList<InvoiceLineDraft> lines, InvoiceDiscountTerms terms, DiscountParty? party = null) =>
        InvoicePricing.Calculate(lines, party ?? Party(), terms);

    private static InvoiceDiscountTerms Automatic(params DiscountRuleSet[] sets) => new() { AutomaticRuleSets = sets };

    // --- Calculation order (spec §43) ---

    [Fact]
    public void DefaultOrder_TakesLineThenItemThenInvoiceDiscount_AndTaxesWhatRemains()
    {
        var category = Guid.NewGuid();
        var spring = RuleSet("SPRING");
        var itemRule = spring.AddRule(DiscountStage.Item, InvoiceDiscountType.Percentage, 5m, itemCategoryId: category);
        var invoiceRule = spring.AddRule(DiscountStage.Invoice, InvoiceDiscountType.FixedAmount, 55m);
        var line = Line(2m, 500m, Guid.NewGuid(), category) with
        {
            DiscountType = InvoiceDiscountType.Percentage, DiscountValue = 10m, Tax = InvoiceLineTax.ForCode(Guid.NewGuid(), 15m),
        };

        var priced = Assert.Single(Price([line], Automatic(spring)));

        // 1000 gross, -10% line = 900, -5% item = 855, -55 invoice = 800, +15% tax on 800 = 120.
        Assert.Equal(1000m, priced.Gross);
        Assert.Equal(100m, priced.LineDiscount);
        Assert.Null(priced.LineDiscountRuleId);
        Assert.Equal(45m, priced.ItemDiscount);
        Assert.Equal(itemRule.Id, priced.ItemDiscountRuleId);
        Assert.Equal(55m, priced.InvoiceDiscount);
        Assert.Equal(invoiceRule.Id, priced.InvoiceDiscountRuleId);
        Assert.Equal(800m, priced.Net);
        Assert.Equal(800m, priced.Taxable);
        Assert.Equal(120m, priced.Tax);
        Assert.Equal(200m, priced.TotalDiscount);
    }

    [Fact]
    public void TaxBeforeDiscount_TaxesTheGrossWhileNetStillCarriesTheDiscount()
    {
        var line = Line(1m, 1000m) with
        {
            DiscountType = InvoiceDiscountType.Percentage, DiscountValue = 20m, Tax = InvoiceLineTax.ForCode(Guid.NewGuid(), 15m),
        };
        var terms = new InvoiceDiscountTerms
        {
            Order = new DiscountCalculationOrder([DiscountStage.Line, DiscountStage.Item, DiscountStage.Invoice], DiscountTaxBase.BeforeDiscount),
        };

        var priced = Assert.Single(Price([line], terms));

        Assert.Equal(800m, priced.Net);
        Assert.Equal(1000m, priced.Taxable);
        Assert.Equal(150m, priced.Tax);
    }

    [Fact]
    public void ReorderingTheStages_ChangesWhatEachLaterStageIsTakenFrom()
    {
        var header = RuleSet("TENOFF");
        header.AddRule(DiscountStage.Invoice, InvoiceDiscountType.Percentage, 10m);
        var line = Line(1m, 1000m) with { DiscountType = InvoiceDiscountType.FixedAmount, DiscountValue = 100m };

        var lineFirst = Assert.Single(Price([line], Automatic(header)));
        var invoiceFirst = Assert.Single(Price([line], Automatic(header) with
        {
            Order = new DiscountCalculationOrder([DiscountStage.Invoice, DiscountStage.Line, DiscountStage.Item], DiscountTaxBase.AfterDiscount),
        }));

        // Line first: 1000 - 100 = 900, then 10% of 900. Invoice first: 10% of 1000, then 100.
        Assert.Equal(90m, lineFirst.InvoiceDiscount);
        Assert.Equal(810m, lineFirst.Net);
        Assert.Equal(100m, invoiceFirst.InvoiceDiscount);
        Assert.Equal(800m, invoiceFirst.Net);
    }

    [Theory]
    [InlineData(DiscountStage.Line, DiscountStage.Line, DiscountStage.Invoice)]
    [InlineData(DiscountStage.Line, DiscountStage.Item, (DiscountStage)99)]
    public void CalculationOrder_MustListEveryStageExactlyOnce(DiscountStage first, DiscountStage second, DiscountStage third)
    {
        Assert.Throws<ArgumentException>(() => new DiscountCalculationOrder([first, second, third], DiscountTaxBase.AfterDiscount));
        Assert.Throws<ArgumentException>(() => DiscountCalculationPolicy.Create(DiscountDirection.Sales, first, second, third, DiscountTaxBase.AfterDiscount));
    }

    [Fact]
    public void CalculationPolicy_ReconfiguredInPlace_ReadsBackAsItsOrder()
    {
        var policy = DiscountCalculationPolicy.Create(
            DiscountDirection.Purchase, DiscountStage.Line, DiscountStage.Item, DiscountStage.Invoice, DiscountTaxBase.AfterDiscount);

        policy.Configure(DiscountStage.Invoice, DiscountStage.Item, DiscountStage.Line, DiscountTaxBase.BeforeDiscount);

        var order = policy.ToOrder();
        Assert.Equal([DiscountStage.Invoice, DiscountStage.Item, DiscountStage.Line], order.Stages);
        Assert.Equal(DiscountTaxBase.BeforeDiscount, order.TaxBase);
    }

    // --- Tiers / breakpoints (Quantity and Volume discounts) ---

    [Fact]
    public void QuantityTiers_TheHighestBreakpointReachedWins()
    {
        var tiers = RuleSet("QTY", DiscountKind.Quantity);
        tiers.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 5m, minimumQuantity: 10m);
        var top = tiers.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 10m, minimumQuantity: 50m);

        var priced = Price([Line(9m, 10m), Line(10m, 10m), Line(60m, 10m)], Automatic(tiers));

        Assert.Equal([0m, 5m, 60m], priced.Select(p => p.LineDiscount));
        Assert.Equal(top.Id, priced[2].LineDiscountRuleId);
    }

    [Theory]
    [InlineData(999, 0)]
    [InlineData(4000, 80)]
    [InlineData(6000, 300)]
    public void VolumeTiers_AreReachedByTheInvoiceAmount(decimal invoiceAmount, decimal expectedDiscount)
    {
        var volume = RuleSet("VOLUME", DiscountKind.Volume);
        volume.AddRule(DiscountStage.Invoice, InvoiceDiscountType.Percentage, 2m, minimumAmount: 1000m);
        volume.AddRule(DiscountStage.Invoice, InvoiceDiscountType.Percentage, 5m, minimumAmount: 5000m);

        var priced = Price([Line(1m, invoiceAmount / 2), Line(1m, invoiceAmount / 2)], Automatic(volume));

        Assert.Equal(expectedDiscount, priced.Sum(p => p.InvoiceDiscount));
    }

    // --- Precedence between rules that could both apply at a stage ---

    [Fact]
    public void Precedence_TheMostSpecificRuleWins_EvenWhenItGivesLess()
    {
        var item = Guid.NewGuid();
        var category = Guid.NewGuid();
        var sets = RuleSet("RANGE");
        var general = sets.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 20m);
        var byCategory = sets.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 10m, itemCategoryId: category);
        var byItem = sets.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 5m, itemId: item);

        var priced = Price(
            [Line(1m, 100m, item, category), Line(1m, 100m, Guid.NewGuid(), category), Line(1m, 100m, Guid.NewGuid(), Guid.NewGuid())],
            Automatic(sets));

        Assert.Equal([byItem.Id, byCategory.Id, general.Id], priced.Select(p => p.LineDiscountRuleId));
        Assert.Equal([5m, 10m, 20m], priced.Select(p => p.LineDiscount));
    }

    [Fact]
    public void Precedence_ACustomersOwnDiscountBeatsAGeneralOne_AndNobodyElseGetsIt()
    {
        var vip = RuleSet("VIP", DiscountKind.Customer, customerId: CustomerId);
        var vipRule = vip.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 3m);
        var everyone = RuleSet("EVERYONE");
        var everyoneRule = everyone.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 10m);

        var forVip = Assert.Single(Price([Line(1m, 100m)], Automatic(vip, everyone)));
        var forOther = Assert.Single(Price([Line(1m, 100m)], Automatic(vip, everyone), Party(customerId: Guid.NewGuid())));

        Assert.Equal(vipRule.Id, forVip.LineDiscountRuleId);
        Assert.Equal(everyoneRule.Id, forOther.LineDiscountRuleId);
    }

    [Fact]
    public void Precedence_AtEqualSpecificity_TheHigherBreakpointWins()
    {
        var sets = RuleSet("TIERS");
        sets.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 8m);
        var tier = sets.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 5m, minimumQuantity: 10m);

        var priced = Assert.Single(Price([Line(12m, 10m)], Automatic(sets)));

        Assert.Equal(tier.Id, priced.LineDiscountRuleId);
        Assert.Equal(6m, priced.LineDiscount);
    }

    [Fact]
    public void Precedence_ThenTheLargerDiscount_ThenTheSetCode()
    {
        var small = RuleSet("SMALL");
        small.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 5m);
        var large = RuleSet("LARGE");
        var largeRule = large.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 7m);
        var bbb = RuleSet("BBB");
        bbb.AddRule(DiscountStage.Line, InvoiceDiscountType.FixedAmount, 5m);
        var aaa = RuleSet("AAA");
        var aaaRule = aaa.AddRule(DiscountStage.Line, InvoiceDiscountType.FixedAmount, 5m);

        Assert.Equal(largeRule.Id, Price([Line(1m, 100m)], Automatic(small, large))[0].LineDiscountRuleId);
        Assert.Equal(aaaRule.Id, Price([Line(1m, 100m)], Automatic(bbb, aaa))[0].LineDiscountRuleId);
    }

    [Fact]
    public void Precedence_ADiscountPickedForTheLineBeatsAnAutomaticOne()
    {
        var everyone = RuleSet("EVERYONE");
        everyone.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 20m);
        var coupon = RuleSet("COUPON5", DiscountKind.Coupon, DiscountApplication.OnRequest);
        var couponRule = coupon.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 5m);

        var priced = Price([Line(1m, 100m) with { DiscountRuleSet = coupon }, Line(1m, 100m)], Automatic(everyone));

        Assert.Equal(couponRule.Id, priced[0].LineDiscountRuleId);
        Assert.Equal(5m, priced[0].LineDiscount);
        Assert.Equal(20m, priced[1].LineDiscount);
    }

    [Fact]
    public void Precedence_ALinesOwnDiscountBeatsTheOnePickedForTheWholeInvoice()
    {
        var headerCoupon = RuleSet("HEADER", DiscountKind.Coupon, DiscountApplication.OnRequest);
        headerCoupon.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 10m);

        var priced = Price(
            [Line(1m, 100m) with { DiscountType = InvoiceDiscountType.Percentage, DiscountValue = 3m }, Line(1m, 100m)],
            new InvoiceDiscountTerms { DiscountRuleSet = headerCoupon });

        Assert.Equal([3m, 10m], priced.Select(p => p.LineDiscount));
    }

    [Fact]
    public void OnRequestDiscounts_AreNeverAppliedAutomatically()
    {
        var coupon = RuleSet("COUPON", DiscountKind.Coupon, DiscountApplication.OnRequest);
        coupon.AddRule(DiscountStage.Invoice, InvoiceDiscountType.Percentage, 10m);

        var unpicked = Price([Line(1m, 100m)], Automatic(coupon));
        var picked = Price([Line(1m, 100m)], new InvoiceDiscountTerms { DiscountRuleSet = coupon });

        Assert.Equal(0m, unpicked[0].InvoiceDiscount);
        Assert.Equal(10m, picked[0].InvoiceDiscount);
    }

    // --- Who and when a set applies to ---

    [Fact]
    public void AutomaticSets_OutOfDateOrDeactivated_AreIgnored()
    {
        var expired = RuleSet("EXPIRED", from: new DateOnly(2025, 1, 1), to: new DateOnly(2025, 12, 31));
        expired.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 10m);
        var retired = RuleSet("RETIRED");
        retired.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 10m);
        retired.Deactivate();

        Assert.Equal(0m, Price([Line(1m, 100m)], Automatic(expired, retired))[0].TotalDiscount);
    }

    [Fact]
    public void CustomerGroupDiscount_AppliesOnlyToMembersOfTheGroup()
    {
        var wholesale = Guid.NewGuid();
        var group = RuleSet("WHOLESALE", DiscountKind.CustomerGroup, customerGroupId: wholesale);
        group.AddRule(DiscountStage.Invoice, InvoiceDiscountType.Percentage, 4m);

        var member = Price([Line(1m, 100m)], Automatic(group), Party(customerGroupId: wholesale));
        var nonMember = Price([Line(1m, 100m)], Automatic(group), Party());

        Assert.Equal(4m, member[0].InvoiceDiscount);
        Assert.Equal(0m, nonMember[0].InvoiceDiscount);
    }

    [Fact]
    public void AFixedRuleThatWouldConsumeTheWholeLine_DoesNotQualify()
    {
        var sets = RuleSet("FIFTY");
        sets.AddRule(DiscountStage.Line, InvoiceDiscountType.FixedAmount, 50m);

        var priced = Price([Line(1m, 30m), Line(1m, 100m)], Automatic(sets));

        Assert.Equal([0m, 50m], priced.Select(p => p.LineDiscount));
    }

    [Fact]
    public void APickedDiscountThatDoesNotApply_IsRefusedRatherThanIgnored()
    {
        var someoneElses = RuleSet("THEIRS", DiscountKind.Customer, DiscountApplication.OnRequest, customerId: Guid.NewGuid());
        someoneElses.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 5m);
        var otherItem = RuleSet("OTHERITEM", DiscountKind.Coupon, DiscountApplication.OnRequest);
        otherItem.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 5m, itemId: Guid.NewGuid());
        var invoiceOnly = RuleSet("INVOICEONLY", DiscountKind.Coupon, DiscountApplication.OnRequest);
        invoiceOnly.AddRule(DiscountStage.Invoice, InvoiceDiscountType.Percentage, 5m, minimumAmount: 10_000m);

        Assert.Throws<ArgumentException>(() => Price([Line(1m, 100m) with { DiscountRuleSet = someoneElses }], InvoiceDiscountTerms.None));
        Assert.Throws<ArgumentException>(() => Price([Line(1m, 100m) with { DiscountRuleSet = otherItem }], InvoiceDiscountTerms.None));
        Assert.Throws<ArgumentException>(() => Price([Line(1m, 100m)], new InvoiceDiscountTerms { DiscountRuleSet = invoiceOnly }));
    }

    [Fact]
    public void AManualDiscountAndAPickedOne_CannotBeCombined()
    {
        var coupon = RuleSet("COUPON", DiscountKind.Coupon, DiscountApplication.OnRequest);
        coupon.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 5m);

        Assert.Throws<ArgumentException>(() => Price(
            [Line(1m, 100m) with { DiscountType = InvoiceDiscountType.Percentage, DiscountValue = 1m, DiscountRuleSet = coupon }],
            InvoiceDiscountTerms.None));
        Assert.Throws<ArgumentException>(() => Price(
            [Line(1m, 100m)],
            new InvoiceDiscountTerms { DiscountType = InvoiceDiscountType.FixedAmount, DiscountValue = 1m, DiscountRuleSet = coupon }));
    }

    // --- Invoice-level discount allocation ---

    [Fact]
    public void AnInvoiceDiscount_IsSharedInProportion_AndAddsBackUpExactly()
    {
        var priced = Price(
            [Line(1m, 100m), Line(1m, 100m), Line(1m, 100m)],
            new InvoiceDiscountTerms { DiscountType = InvoiceDiscountType.FixedAmount, DiscountValue = 10m });

        // 10 / 3 = 3.3333 each; the 0.0001 left over goes to the first of the equally largest lines.
        Assert.Equal([3.3334m, 3.3333m, 3.3333m], priced.Select(p => p.InvoiceDiscount));
        Assert.Equal(10m, priced.Sum(p => p.InvoiceDiscount));
    }

    [Fact]
    public void AManualInvoiceDiscountOfTheWholeInvoice_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Price(
            [Line(1m, 100m)], new InvoiceDiscountTerms { DiscountType = InvoiceDiscountType.FixedAmount, DiscountValue = 100m }));
    }

    // --- Rule set / rule invariants ---

    [Fact]
    public void RuleSet_KindIsEnforced()
    {
        var from = new DateOnly(2026, 1, 1);

        Assert.Throws<ArgumentException>(() => DiscountRuleSet.Create("C", "C", null, DiscountKind.Customer, DiscountDirection.Sales, DiscountApplication.Automatic, from));
        Assert.Throws<ArgumentException>(() => DiscountRuleSet.Create("G", "G", null, DiscountKind.CustomerGroup, DiscountDirection.Sales, DiscountApplication.Automatic, from));
        Assert.Throws<ArgumentException>(() => DiscountRuleSet.Create("S", "S", null, DiscountKind.Supplier, DiscountDirection.Purchase, DiscountApplication.Automatic, from));
        Assert.Throws<ArgumentException>(() => DiscountRuleSet.Create("K", "K", null, DiscountKind.Contract, DiscountDirection.Sales, DiscountApplication.Automatic, from));
        Assert.Throws<ArgumentException>(() => DiscountRuleSet.Create("P", "P", null, DiscountKind.Promotion, DiscountDirection.Sales, DiscountApplication.Automatic, from));
        Assert.Throws<ArgumentException>(() => DiscountRuleSet.Create("X", "X", null, DiscountKind.Coupon, DiscountDirection.Sales, DiscountApplication.Automatic, from));
        Assert.Throws<ArgumentException>(() => DiscountRuleSet.Create("W", "W", null, DiscountKind.Wholesale, DiscountDirection.Purchase, DiscountApplication.Automatic, from));
    }

    [Fact]
    public void RuleSet_PartyMustMatchTheDirection()
    {
        var from = new DateOnly(2026, 1, 1);

        Assert.Throws<ArgumentException>(() => DiscountRuleSet.Create(
            "A", "A", null, DiscountKind.Seasonal, DiscountDirection.Purchase, DiscountApplication.Automatic, from, from.AddDays(30), customerId: Guid.NewGuid()));
        Assert.Throws<ArgumentException>(() => DiscountRuleSet.Create(
            "B", "B", null, DiscountKind.Seasonal, DiscountDirection.Sales, DiscountApplication.Automatic, from, from.AddDays(30), supplierId: Guid.NewGuid()));
        Assert.Throws<ArgumentException>(() => DiscountRuleSet.Create(
            "C", "C", null, DiscountKind.Seasonal, DiscountDirection.Sales, DiscountApplication.Automatic, from, from.AddDays(-1)));
    }

    [Fact]
    public void RuleSet_SupplierDiscount_AppliesToThatSuppliersPurchasesOnly()
    {
        var supplierId = Guid.NewGuid();
        var set = DiscountRuleSet.Create(
            "acme-terms", "Acme terms", "شروط أكمي", DiscountKind.Supplier, DiscountDirection.Purchase, DiscountApplication.Automatic,
            new DateOnly(2026, 1, 1), supplierId: supplierId);

        Assert.Equal("ACME-TERMS", set.Code);
        Assert.True(set.AppliesTo(new DiscountParty(DiscountDirection.Purchase, InvoiceDate, SupplierId: supplierId)));
        Assert.False(set.AppliesTo(new DiscountParty(DiscountDirection.Purchase, InvoiceDate, SupplierId: Guid.NewGuid())));
        Assert.False(set.AppliesTo(new DiscountParty(DiscountDirection.Sales, InvoiceDate, SupplierId: supplierId)));
    }

    [Fact]
    public void Rules_AreValidatedAgainstTheirStage()
    {
        var set = RuleSet("RULES");

        Assert.Throws<ArgumentException>(() => set.AddRule(DiscountStage.Item, InvoiceDiscountType.Percentage, 5m));
        Assert.Throws<ArgumentException>(() => set.AddRule(DiscountStage.Invoice, InvoiceDiscountType.Percentage, 5m, itemId: Guid.NewGuid()));
        Assert.Throws<ArgumentException>(() => set.AddRule(DiscountStage.Invoice, InvoiceDiscountType.Percentage, 5m, minimumQuantity: 2m));
        Assert.Throws<ArgumentException>(() => set.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 5m, minimumAmount: 100m));
        Assert.Throws<ArgumentException>(() => set.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 5m, Guid.NewGuid(), Guid.NewGuid()));
        Assert.Throws<ArgumentOutOfRangeException>(() => set.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 100m));
        Assert.Throws<ArgumentOutOfRangeException>(() => set.AddRule(DiscountStage.Line, InvoiceDiscountType.FixedAmount, 0m));
        Assert.Empty(set.Rules);
    }

    [Fact]
    public void Rules_AreValidatedAgainstTheSetsKind()
    {
        Assert.Throws<ArgumentException>(() => RuleSet("QTY", DiscountKind.Quantity).AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 5m));
        Assert.Throws<ArgumentException>(() => RuleSet("VOL", DiscountKind.Volume).AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 5m, minimumQuantity: 5m));
        Assert.Throws<ArgumentException>(() => RuleSet("ITM", DiscountKind.Item).AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 5m));
    }

    [Fact]
    public void Rules_AreAppendedInOrder_AndCannotBeAddedToARetiredSet()
    {
        var set = RuleSet("ORDER");
        var first = set.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 5m);
        var second = set.AddRule(DiscountStage.Invoice, InvoiceDiscountType.FixedAmount, 5m);
        set.Deactivate();

        Assert.Equal([0, 1], new[] { first.SortOrder, second.SortOrder });
        Assert.All(set.Rules, r => Assert.Equal(set.Id, r.DiscountRuleSetId));
        Assert.Throws<InvalidOperationException>(() => set.AddRule(DiscountStage.Line, InvoiceDiscountType.Percentage, 1m));
    }
}
