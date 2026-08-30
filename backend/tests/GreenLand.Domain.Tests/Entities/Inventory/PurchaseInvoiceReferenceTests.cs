using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Domain.Tests.Entities.Inventory;

public class PurchaseInvoiceReferenceTests
{
    private static readonly Guid PurchaseOrderId = Guid.NewGuid();

    private static PurchaseInvoiceReference CreateReference(
        decimal invoicedQuantity = 10m,
        decimal invoicedAmount = 100m,
        decimal quantityTolerance = 0m,
        decimal priceTolerance = 0m) =>
        PurchaseInvoiceReference.Create(
            PurchaseOrderId, "INV-001", new DateOnly(2026, 8, 1), invoicedQuantity, invoicedAmount,
            quantityTolerance: quantityTolerance, priceTolerance: priceTolerance);

    [Fact]
    public void Create_StartsUnmatched()
    {
        var reference = CreateReference();

        Assert.Equal(InvoiceMatchStatus.Unmatched, reference.MatchStatus);
    }

    [Fact]
    public void Create_BlankInvoiceNumber_Throws()
    {
        Assert.Throws<ArgumentException>(() => PurchaseInvoiceReference.Create(
            PurchaseOrderId, "   ", new DateOnly(2026, 8, 1), 10m, 100m));
    }

    [Fact]
    public void Create_ToleranceAboveOne_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => PurchaseInvoiceReference.Create(
            PurchaseOrderId, "INV-001", new DateOnly(2026, 8, 1), 10m, 100m, quantityTolerance: 1.5m));
    }

    [Fact]
    public void ApplyMatch_ExactMatch_IsMatched()
    {
        var reference = CreateReference();

        reference.ApplyMatch(acceptedQuantity: 10m, acceptedValue: 100m);

        Assert.Equal(InvoiceMatchStatus.Matched, reference.MatchStatus);
    }

    [Fact]
    public void ApplyMatch_QuantityOverBilled_FlagsQuantityVariance()
    {
        var reference = CreateReference(invoicedQuantity: 12m, invoicedAmount: 100m);

        reference.ApplyMatch(acceptedQuantity: 10m, acceptedValue: 100m);

        Assert.Equal(InvoiceMatchStatus.VarianceQuantity, reference.MatchStatus);
    }

    [Fact]
    public void ApplyMatch_PriceOverBilled_FlagsPriceVariance()
    {
        var reference = CreateReference(invoicedQuantity: 10m, invoicedAmount: 130m);

        reference.ApplyMatch(acceptedQuantity: 10m, acceptedValue: 100m);

        Assert.Equal(InvoiceMatchStatus.VariancePrice, reference.MatchStatus);
    }

    [Fact]
    public void ApplyMatch_BothOverBilled_FlagsBoth()
    {
        var reference = CreateReference(invoicedQuantity: 12m, invoicedAmount: 130m);

        reference.ApplyMatch(acceptedQuantity: 10m, acceptedValue: 100m);

        Assert.Equal(InvoiceMatchStatus.VarianceBoth, reference.MatchStatus);
    }

    [Fact]
    public void ApplyMatch_WithinTolerance_IsMatched()
    {
        // 2% over on both, with 5% allowed by contract.
        var reference = CreateReference(invoicedQuantity: 10.2m, invoicedAmount: 102m, quantityTolerance: 0.05m, priceTolerance: 0.05m);

        reference.ApplyMatch(acceptedQuantity: 10m, acceptedValue: 100m);

        Assert.Equal(InvoiceMatchStatus.Matched, reference.MatchStatus);
    }

    [Fact]
    public void ApplyMatch_UnderBilled_IsStillAVariance()
    {
        // Being under-billed is a variance too: the paperwork disagrees with the goods either way.
        var reference = CreateReference(invoicedQuantity: 8m, invoicedAmount: 100m);

        reference.ApplyMatch(acceptedQuantity: 10m, acceptedValue: 100m);

        Assert.Equal(InvoiceMatchStatus.VarianceQuantity, reference.MatchStatus);
    }

    [Fact]
    public void ApplyMatch_AgainstNothingAccepted_IsATotalVariance()
    {
        // Everything was rejected but the supplier still invoiced — the case the match must catch.
        var reference = CreateReference(invoicedQuantity: 10m, invoicedAmount: 100m);

        reference.ApplyMatch(acceptedQuantity: 0m, acceptedValue: 0m);

        Assert.Equal(InvoiceMatchStatus.VarianceBoth, reference.MatchStatus);
    }

    [Fact]
    public void ApplyMatch_IsRecomputedOnEachCall()
    {
        var reference = CreateReference();
        reference.ApplyMatch(acceptedQuantity: 5m, acceptedValue: 50m);
        Assert.Equal(InvoiceMatchStatus.VarianceBoth, reference.MatchStatus);

        reference.ApplyMatch(acceptedQuantity: 10m, acceptedValue: 100m);

        Assert.Equal(InvoiceMatchStatus.Matched, reference.MatchStatus);
    }
}
