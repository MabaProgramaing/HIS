using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class SalesInvoiceTests
{
    private static SalesInvoice CreateHeader(Guid? taxAccountId = null) =>
        SalesInvoice.Create(
            id => $"INV-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow),
            Guid.NewGuid(), Guid.NewGuid(), taxAccountId);

    private static SalesInvoice CreateDraft(decimal amount = 100m)
    {
        var invoice = CreateHeader();
        invoice.AddLine(null, "Consulting", 1m, amount);
        return invoice;
    }

    [Fact]
    public void Create_StartsInDraftStatus()
    {
        var invoice = CreateDraft();

        Assert.Equal(SalesInvoiceStatus.Draft, invoice.Status);
        Assert.Null(invoice.JournalEntryId);
    }

    [Fact]
    public void Create_HasNoLinesAndZeroTotals()
    {
        var invoice = CreateHeader();

        Assert.Empty(invoice.Lines);
        Assert.Equal(0m, invoice.Amount);
        Assert.Equal(0m, invoice.Balance);
    }

    [Fact]
    public void MarkPosted_WithNoLines_Throws()
    {
        var invoice = CreateHeader();

        Assert.Throws<InvalidOperationException>(() => invoice.MarkPosted(Guid.NewGuid()));
    }

    [Fact]
    public void AddLine_SeveralLines_TotalsAreTheSumOfTheLines()
    {
        var invoice = CreateHeader(taxAccountId: Guid.NewGuid());
        var taxCodeId = Guid.NewGuid();

        invoice.AddLine(null, "Consultation", 2m, 150m, tax: InvoiceLineTax.ForCode(taxCodeId, 15m));
        invoice.AddLine(null, "Dressing", 4m, 25m, InvoiceDiscountType.Percentage, 10m);

        Assert.Equal(2, invoice.Lines.Count);
        Assert.Equal(400m, invoice.Subtotal);
        Assert.Equal(10m, invoice.DiscountTotal);
        Assert.Equal(390m, invoice.NetTotal);
        Assert.Equal(45m, invoice.TaxTotal);
        Assert.Equal(435m, invoice.Amount);
        Assert.Equal(invoice.Lines.Sum(l => l.LineTotal), invoice.Amount);
        Assert.Equal([1, 2], invoice.Lines.Select(l => l.LineNumber));
    }

    [Fact]
    public void AddLine_TaxIsChargedOnTheDiscountedAmount()
    {
        var invoice = CreateHeader(taxAccountId: Guid.NewGuid());

        var line = invoice.AddLine(null, "Consultation", 1m, 200m, InvoiceDiscountType.FixedAmount, 50m, tax: InvoiceLineTax.ForCode(Guid.NewGuid(), 10m));

        Assert.Equal(200m, line.GrossAmount);
        Assert.Equal(50m, line.DiscountAmount);
        Assert.Equal(150m, line.NetAmount);
        Assert.Equal(15m, line.TaxAmount);
        Assert.Equal(165m, line.LineTotal);
    }

    [Fact]
    public void AddLine_CompoundTaxGroup_TaxesTheEarlierTaxToo()
    {
        var invoice = CreateHeader(taxAccountId: Guid.NewGuid());
        var federal = Guid.NewGuid();
        var local = Guid.NewGuid();
        var group = InvoiceLineTax.ForGroup(Guid.NewGuid(), [new TaxRateComponent(federal, 10m, false), new TaxRateComponent(local, 5m, true)]);

        var line = invoice.AddLine(null, "Consultation", 1m, 1000m, tax: group);

        // 10% of 1000 = 100, then 5% of (1000 + 100) = 55.
        Assert.Equal(155m, line.TaxAmount);
        Assert.Equal(group.TaxGroupId, line.TaxGroupId);
        Assert.Null(line.TaxCodeId);
    }

    [Fact]
    public void AddLine_RoundsTaxToFourDecimalsTheSameWayTaxTransactionDoes()
    {
        var invoice = CreateHeader(taxAccountId: Guid.NewGuid());
        var taxCodeId = Guid.NewGuid();

        var line = invoice.AddLine(null, "Consultation", 3m, 33.3333m, tax: InvoiceLineTax.ForCode(taxCodeId, 15m));
        var transaction = TaxTransaction.Create(
            taxCodeId, TaxDirection.Output, new DateOnly(2026, 1, 15), line.NetAmount, 15m, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(transaction.TaxAmount, line.TaxAmount);
    }

    [Fact]
    public void AddLine_WithoutRevenueAccount_UsesTheInvoiceDefault()
    {
        var invoice = CreateHeader();
        var otherRevenue = Guid.NewGuid();

        var defaulted = invoice.AddLine(null, "Consultation", 1m, 10m);
        var explicitLine = invoice.AddLine(null, "Lab", 1m, 10m, revenueAccountId: otherRevenue);

        Assert.Equal(invoice.RevenueAccountId, defaulted.RevenueAccountId);
        Assert.Equal(otherRevenue, explicitLine.RevenueAccountId);
    }

    [Fact]
    public void AddLine_TaxedLineWithoutTaxAccount_Throws()
    {
        var invoice = CreateHeader();

        Assert.Throws<InvalidOperationException>(() =>
            invoice.AddLine(null, "Consultation", 1m, 10m, tax: InvoiceLineTax.ForCode(Guid.NewGuid(), 15m)));
    }

    [Fact]
    public void AddLine_AfterPosting_Throws()
    {
        var invoice = CreateDraft();
        invoice.MarkPosted(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => invoice.AddLine(null, "Late", 1m, 10m));
    }

    [Fact]
    public void AddLine_NoItemAndNoDescription_Throws()
    {
        var invoice = CreateHeader();

        Assert.Throws<ArgumentException>(() => invoice.AddLine(null, "  ", 1m, 10m));
    }

    [Theory]
    [InlineData(0, 10, null, 0)]
    [InlineData(1, 0, null, 0)]
    [InlineData(1, 10, InvoiceDiscountType.FixedAmount, 10)]
    [InlineData(1, 10, InvoiceDiscountType.Percentage, 101)]
    [InlineData(1, 10, null, 5)]
    public void AddLine_InvalidAmounts_Throws(decimal quantity, decimal unitPrice, InvoiceDiscountType? discountType, decimal discountValue)
    {
        var invoice = CreateHeader();

        Assert.ThrowsAny<ArgumentException>(() => invoice.AddLine(null, "Line", quantity, unitPrice, discountType, discountValue));
    }

    [Fact]
    public void MarkPosted_FromDraft_Succeeds()
    {
        var invoice = CreateDraft();
        var journalEntryId = Guid.NewGuid();

        invoice.MarkPosted(journalEntryId);

        Assert.Equal(SalesInvoiceStatus.Posted, invoice.Status);
        Assert.Equal(journalEntryId, invoice.JournalEntryId);
    }

    [Fact]
    public void MarkPosted_Twice_Throws()
    {
        var invoice = CreateDraft();
        invoice.MarkPosted(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => invoice.MarkPosted(Guid.NewGuid()));
    }

    [Fact]
    public void MarkVoided_FromPosted_Succeeds()
    {
        var invoice = CreateDraft();
        invoice.MarkPosted(Guid.NewGuid());
        var reversalId = Guid.NewGuid();

        invoice.MarkVoided(reversalId);

        Assert.Equal(SalesInvoiceStatus.Voided, invoice.Status);
        Assert.Equal(reversalId, invoice.VoidJournalEntryId);
    }

    [Fact]
    public void MarkVoided_FromDraft_Throws()
    {
        var invoice = CreateDraft();

        Assert.Throws<InvalidOperationException>(() => invoice.MarkVoided(Guid.NewGuid()));
    }

    [Fact]
    public void Cancel_FromDraft_Succeeds()
    {
        var invoice = CreateDraft();

        invoice.Cancel();

        Assert.Equal(SalesInvoiceStatus.Cancelled, invoice.Status);
    }

    [Fact]
    public void Cancel_AfterPosted_Throws()
    {
        var invoice = CreateDraft();
        invoice.MarkPosted(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => invoice.Cancel());
    }

    [Fact]
    public void ApplyPayment_FullAmount_TransitionsToPaid()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());

        invoice.ApplyPayment(100m);

        Assert.Equal(SalesInvoiceStatus.Paid, invoice.Status);
        Assert.Equal(100m, invoice.AmountPaid);
        Assert.Equal(0m, invoice.Balance);
    }

    [Fact]
    public void ApplyPayment_PartialAmount_TransitionsToPartiallyPaid()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());

        invoice.ApplyPayment(40m);

        Assert.Equal(SalesInvoiceStatus.PartiallyPaid, invoice.Status);
        Assert.Equal(40m, invoice.AmountPaid);
        Assert.Equal(60m, invoice.Balance);
    }

    [Fact]
    public void ApplyPayment_TwoPartialPaymentsCoveringFullAmount_TransitionsToPaid()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());

        invoice.ApplyPayment(40m);
        invoice.ApplyPayment(60m);

        Assert.Equal(SalesInvoiceStatus.Paid, invoice.Status);
        Assert.Equal(100m, invoice.AmountPaid);
        Assert.Equal(0m, invoice.Balance);
    }

    [Fact]
    public void ApplyPayment_FromDraft_Throws()
    {
        var invoice = CreateDraft();

        Assert.Throws<InvalidOperationException>(() => invoice.ApplyPayment(100m));
    }

    [Fact]
    public void ApplyPayment_ExceedingBalance_Throws()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());

        Assert.Throws<ArgumentOutOfRangeException>(() => invoice.ApplyPayment(150m));
    }

    [Fact]
    public void ApplyPayment_ExceedingRemainingBalanceAfterPartial_Throws()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ApplyPayment(40m);

        Assert.Throws<ArgumentOutOfRangeException>(() => invoice.ApplyPayment(61m));
    }

    [Fact]
    public void ApplyPayment_AfterFullyPaid_Throws()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ApplyPayment(100m);

        Assert.Throws<InvalidOperationException>(() => invoice.ApplyPayment(1m));
    }

    [Fact]
    public void UndoPayment_FullyPaidInvoice_TransitionsBackToPartiallyPaid()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ApplyPayment(100m);

        invoice.UndoPayment(40m);

        Assert.Equal(SalesInvoiceStatus.PartiallyPaid, invoice.Status);
        Assert.Equal(60m, invoice.AmountPaid);
        Assert.Equal(40m, invoice.Balance);
    }

    [Fact]
    public void UndoPayment_EntirePaymentOnPartiallyPaidInvoice_TransitionsBackToPosted()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ApplyPayment(40m);

        invoice.UndoPayment(40m);

        Assert.Equal(SalesInvoiceStatus.Posted, invoice.Status);
        Assert.Equal(0m, invoice.AmountPaid);
        Assert.Equal(100m, invoice.Balance);
    }

    [Fact]
    public void UndoPayment_FromDraft_Throws()
    {
        var invoice = CreateDraft();

        Assert.Throws<InvalidOperationException>(() => invoice.UndoPayment(1m));
    }

    [Fact]
    public void UndoPayment_MoreThanAmountPaid_Throws()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ApplyPayment(40m);

        Assert.Throws<ArgumentOutOfRangeException>(() => invoice.UndoPayment(41m));
    }

    [Fact]
    public void ApplyCreditNote_PartialAmount_TransitionsToPartiallyPaidAndTracksSeparatelyFromAmountPaid()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());

        invoice.ApplyCreditNote(30m);

        Assert.Equal(SalesInvoiceStatus.PartiallyPaid, invoice.Status);
        Assert.Equal(30m, invoice.AmountCredited);
        Assert.Equal(0m, invoice.AmountPaid);
        Assert.Equal(70m, invoice.Balance);
    }

    [Fact]
    public void ApplyCreditNote_FullAmount_TransitionsToPaid()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());

        invoice.ApplyCreditNote(100m);

        Assert.Equal(SalesInvoiceStatus.Paid, invoice.Status);
        Assert.Equal(0m, invoice.Balance);
    }

    [Fact]
    public void ApplyCreditNote_CombinedWithPayment_BothReduceTheSameBalance()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());

        invoice.ApplyPayment(40m);
        invoice.ApplyCreditNote(60m);

        Assert.Equal(SalesInvoiceStatus.Paid, invoice.Status);
        Assert.Equal(0m, invoice.Balance);
    }

    [Fact]
    public void ApplyCreditNote_ExceedingBalance_Throws()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());

        Assert.Throws<ArgumentOutOfRangeException>(() => invoice.ApplyCreditNote(101m));
    }

    [Fact]
    public void ApplyCreditNote_FromDraft_Throws()
    {
        var invoice = CreateDraft();

        Assert.Throws<InvalidOperationException>(() => invoice.ApplyCreditNote(1m));
    }

    [Fact]
    public void UndoCreditNote_PartialAmount_TransitionsBackToPartiallyPaid()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ApplyCreditNote(100m);

        invoice.UndoCreditNote(40m);

        Assert.Equal(SalesInvoiceStatus.PartiallyPaid, invoice.Status);
        Assert.Equal(60m, invoice.AmountCredited);
        Assert.Equal(40m, invoice.Balance);
    }

    [Fact]
    public void UndoCreditNote_EntireCreditOnPartiallyPaidInvoice_TransitionsBackToPosted()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ApplyCreditNote(40m);

        invoice.UndoCreditNote(40m);

        Assert.Equal(SalesInvoiceStatus.Posted, invoice.Status);
        Assert.Equal(0m, invoice.AmountCredited);
        Assert.Equal(100m, invoice.Balance);
    }

    [Fact]
    public void UndoCreditNote_MoreThanAmountCredited_Throws()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ApplyCreditNote(40m);

        Assert.Throws<ArgumentOutOfRangeException>(() => invoice.UndoCreditNote(41m));
    }

    [Fact]
    public void UndoCreditNote_FromDraft_Throws()
    {
        var invoice = CreateDraft();

        Assert.Throws<InvalidOperationException>(() => invoice.UndoCreditNote(1m));
    }

    [Fact]
    public void UndoPayment_WithCreditNoteStillOutstanding_StaysPartiallyPaidNotPosted()
    {
        // Regression test: a payment and a credit note both reduce the same Balance, so undoing a
        // payment must check whether the *whole* balance is back to Amount, not just AmountPaid --
        // otherwise this would wrongly report Posted while AmountCredited still leaves a real
        // reduction against the invoice's original amount.
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ApplyPayment(40m);
        invoice.ApplyCreditNote(30m);

        invoice.UndoPayment(40m);

        Assert.Equal(SalesInvoiceStatus.PartiallyPaid, invoice.Status);
        Assert.Equal(70m, invoice.Balance);
    }

    [Fact]
    public void AssignSalesperson_NewDraftInvoice_StartsUnattributed()
    {
        var invoice = CreateDraft();

        Assert.Null(invoice.SalespersonId);
    }

    [Fact]
    public void AssignSalesperson_ValidId_SetsSalespersonId()
    {
        var invoice = CreateDraft();
        var salespersonId = Guid.NewGuid();

        invoice.AssignSalesperson(salespersonId);

        Assert.Equal(salespersonId, invoice.SalespersonId);
    }

    [Fact]
    public void AssignSalesperson_Null_ClearsAPreviousAssignment()
    {
        var invoice = CreateDraft();
        invoice.AssignSalesperson(Guid.NewGuid());

        invoice.AssignSalesperson(null);

        Assert.Null(invoice.SalespersonId);
    }

    [Fact]
    public void AssignSalesperson_UnrestrictedByStatus_WorksOnAPostedInvoiceToo()
    {
        var invoice = CreateDraft();
        invoice.MarkPosted(Guid.NewGuid());
        var salespersonId = Guid.NewGuid();

        invoice.AssignSalesperson(salespersonId);

        Assert.Equal(salespersonId, invoice.SalespersonId);
    }
}
