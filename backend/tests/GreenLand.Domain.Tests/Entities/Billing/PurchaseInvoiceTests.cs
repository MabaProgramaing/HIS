using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class PurchaseInvoiceTests
{
    private static PurchaseInvoice CreateHeader(Guid? taxAccountId = null) =>
        PurchaseInvoice.Create(
            id => $"PINV-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow),
            Guid.NewGuid(), Guid.NewGuid(), taxAccountId);

    private static PurchaseInvoice CreateDraft(decimal amount = 100m)
    {
        var invoice = CreateHeader();
        invoice.SetLines([new InvoiceLineDraft(null, "Gauze", 1m, amount)]);
        return invoice;
    }

    [Fact]
    public void Create_StartsInDraftStatus()
    {
        var invoice = CreateDraft();

        Assert.Equal(PurchaseInvoiceStatus.Draft, invoice.Status);
        Assert.Null(invoice.JournalEntryId);
    }

    [Fact]
    public void MarkPosted_WithNoLines_Throws()
    {
        var invoice = CreateHeader();

        Assert.Throws<InvalidOperationException>(() => invoice.MarkPosted(Guid.NewGuid()));
    }

    [Fact]
    public void SetLines_SeveralLines_TotalsAreTheSumOfTheLines()
    {
        var invoice = CreateHeader(taxAccountId: Guid.NewGuid());

        invoice.SetLines(
        [
            new InvoiceLineDraft(null, "Gauze", 10m, 12m)
            {
                DiscountType = InvoiceDiscountType.FixedAmount, DiscountValue = 20m, Tax = InvoiceLineTax.ForCode(Guid.NewGuid(), 15m),
            },
            new InvoiceLineDraft(null, "Courier", 1m, 30m),
        ]);

        Assert.Equal(150m, invoice.Subtotal);
        Assert.Equal(20m, invoice.DiscountTotal);
        Assert.Equal(130m, invoice.NetTotal);
        Assert.Equal(15m, invoice.TaxTotal);
        Assert.Equal(145m, invoice.Amount);
        Assert.Equal(145m, invoice.Balance);
    }

    [Fact]
    public void SetLines_WithoutExpenseAccount_UsesTheInvoiceDefault()
    {
        var invoice = CreateHeader();
        var otherExpense = Guid.NewGuid();

        var lines = invoice.SetLines(
            [new InvoiceLineDraft(null, "Gauze", 1m, 10m), new InvoiceLineDraft(null, "Courier", 1m, 10m) { AccountId = otherExpense }]);

        Assert.Equal(invoice.ExpenseAccountId, lines[0].ExpenseAccountId);
        Assert.Equal(otherExpense, lines[1].ExpenseAccountId);
    }

    [Fact]
    public void SetLines_TaxedLineWithoutTaxAccount_Throws()
    {
        var invoice = CreateHeader();

        Assert.Throws<InvalidOperationException>(() =>
            invoice.SetLines([new InvoiceLineDraft(null, "Gauze", 1m, 10m) { Tax = InvoiceLineTax.ForCode(Guid.NewGuid(), 15m) }]));
    }

    [Fact]
    public void MarkPosted_FromDraft_Succeeds()
    {
        var invoice = CreateDraft();
        var journalEntryId = Guid.NewGuid();

        invoice.MarkPosted(journalEntryId);

        Assert.Equal(PurchaseInvoiceStatus.Posted, invoice.Status);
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

        Assert.Equal(PurchaseInvoiceStatus.Voided, invoice.Status);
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

        Assert.Equal(PurchaseInvoiceStatus.Cancelled, invoice.Status);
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

        Assert.Equal(PurchaseInvoiceStatus.Paid, invoice.Status);
        Assert.Equal(100m, invoice.AmountPaid);
        Assert.Equal(0m, invoice.Balance);
    }

    [Fact]
    public void ApplyPayment_PartialAmount_TransitionsToPartiallyPaid()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());

        invoice.ApplyPayment(30m);

        Assert.Equal(PurchaseInvoiceStatus.PartiallyPaid, invoice.Status);
        Assert.Equal(70m, invoice.Balance);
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
    public void UndoPayment_FullyPaidInvoice_TransitionsBackToPartiallyPaid()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ApplyPayment(100m);

        invoice.UndoPayment(40m);

        Assert.Equal(PurchaseInvoiceStatus.PartiallyPaid, invoice.Status);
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

        Assert.Equal(PurchaseInvoiceStatus.Posted, invoice.Status);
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
    public void ApplyDebitNote_PartialAmount_TransitionsToPartiallyPaidAndTracksSeparatelyFromAmountPaid()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());

        invoice.ApplyDebitNote(30m);

        Assert.Equal(PurchaseInvoiceStatus.PartiallyPaid, invoice.Status);
        Assert.Equal(30m, invoice.AmountCredited);
        Assert.Equal(0m, invoice.AmountPaid);
        Assert.Equal(70m, invoice.Balance);
    }

    [Fact]
    public void ApplyDebitNote_FullAmount_TransitionsToPaid()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());

        invoice.ApplyDebitNote(100m);

        Assert.Equal(PurchaseInvoiceStatus.Paid, invoice.Status);
        Assert.Equal(0m, invoice.Balance);
    }

    [Fact]
    public void ApplyDebitNote_ExceedingBalance_Throws()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());

        Assert.Throws<ArgumentOutOfRangeException>(() => invoice.ApplyDebitNote(101m));
    }

    [Fact]
    public void ApplyDebitNote_FromDraft_Throws()
    {
        var invoice = CreateDraft();

        Assert.Throws<InvalidOperationException>(() => invoice.ApplyDebitNote(1m));
    }

    [Fact]
    public void UndoDebitNote_EntireDebitOnPartiallyPaidInvoice_TransitionsBackToPosted()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ApplyDebitNote(40m);

        invoice.UndoDebitNote(40m);

        Assert.Equal(PurchaseInvoiceStatus.Posted, invoice.Status);
        Assert.Equal(0m, invoice.AmountCredited);
        Assert.Equal(100m, invoice.Balance);
    }

    [Fact]
    public void UndoDebitNote_MoreThanAmountCredited_Throws()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ApplyDebitNote(40m);

        Assert.Throws<ArgumentOutOfRangeException>(() => invoice.UndoDebitNote(41m));
    }

    [Fact]
    public void UndoPayment_WithDebitNoteStillOutstanding_StaysPartiallyPaidNotPosted()
    {
        var invoice = CreateDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ApplyPayment(40m);
        invoice.ApplyDebitNote(30m);

        invoice.UndoPayment(40m);

        Assert.Equal(PurchaseInvoiceStatus.PartiallyPaid, invoice.Status);
        Assert.Equal(70m, invoice.Balance);
    }

    [Fact]
    public void LinkToGoodsReceipt_DraftInvoice_RepointsExpenseAccountAndSetsReference()
    {
        var invoice = CreateDraft();
        var referenceId = Guid.NewGuid();
        var grniAccountId = Guid.NewGuid();

        invoice.LinkToGoodsReceipt(referenceId, grniAccountId);

        Assert.Equal(referenceId, invoice.PurchaseInvoiceReferenceId);
        Assert.Equal(grniAccountId, invoice.ExpenseAccountId);
    }

    [Fact]
    public void LinkToGoodsReceipt_RepointsEveryLineIncludingOnesWithTheirOwnExpenseAccount()
    {
        var invoice = CreateHeader();
        invoice.SetLines(
            [new InvoiceLineDraft(null, "Gauze", 1m, 10m), new InvoiceLineDraft(null, "Syringes", 1m, 10m) { AccountId = Guid.NewGuid() }]);
        var grniAccountId = Guid.NewGuid();

        invoice.LinkToGoodsReceipt(Guid.NewGuid(), grniAccountId);

        Assert.All(invoice.Lines, l => Assert.Equal(grniAccountId, l.ExpenseAccountId));
    }

    [Fact]
    public void SetLines_AfterLinkingToGoodsReceipt_AlwaysDebitsGrni()
    {
        var invoice = CreateHeader();
        var grniAccountId = Guid.NewGuid();
        invoice.LinkToGoodsReceipt(Guid.NewGuid(), grniAccountId);

        var line = invoice.SetLines([new InvoiceLineDraft(null, "Gauze", 1m, 10m) { AccountId = Guid.NewGuid() }])[0];

        Assert.Equal(grniAccountId, line.ExpenseAccountId);
    }

    [Fact]
    public void LinkToGoodsReceipt_AlreadyPostedInvoice_Throws()
    {
        var invoice = CreateDraft();
        invoice.MarkPosted(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => invoice.LinkToGoodsReceipt(Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public void LinkToGoodsReceipt_EmptyReferenceId_Throws()
    {
        var invoice = CreateDraft();

        Assert.Throws<ArgumentException>(() => invoice.LinkToGoodsReceipt(Guid.Empty, Guid.NewGuid()));
    }

    [Fact]
    public void LinkToGoodsReceipt_EmptyAccountId_Throws()
    {
        var invoice = CreateDraft();

        Assert.Throws<ArgumentException>(() => invoice.LinkToGoodsReceipt(Guid.NewGuid(), Guid.Empty));
    }

    [Fact]
    public void OverrideMatch_LinkedDraft_RecordsReasonWhoAndWhen()
    {
        var invoice = CreateDraft();
        invoice.LinkToGoodsReceipt(Guid.NewGuid(), Guid.NewGuid());
        var at = new DateTimeOffset(2026, 9, 21, 10, 0, 0, TimeSpan.Zero);

        invoice.OverrideMatch("  short shipment, credit agreed  ", "manager", at);

        Assert.True(invoice.IsMatchOverridden);
        Assert.Equal("short shipment, credit agreed", invoice.MatchOverrideReason);
        Assert.Equal("manager", invoice.MatchOverriddenBy);
        Assert.Equal(at, invoice.MatchOverriddenAt);
    }

    [Fact]
    public void OverrideMatch_NotLinked_Throws()
    {
        var invoice = CreateDraft();

        Assert.Throws<InvalidOperationException>(() => invoice.OverrideMatch("reason", "manager", DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void OverrideMatch_WithoutAReason_Throws(string reason)
    {
        var invoice = CreateDraft();
        invoice.LinkToGoodsReceipt(Guid.NewGuid(), Guid.NewGuid());

        Assert.Throws<ArgumentException>(() => invoice.OverrideMatch(reason, "manager", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void OverrideMatch_AlreadyPosted_Throws()
    {
        var invoice = CreateDraft();
        invoice.LinkToGoodsReceipt(Guid.NewGuid(), Guid.NewGuid());
        invoice.MarkPosted(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => invoice.OverrideMatch("reason", "manager", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void LinkToGoodsReceipt_ADifferentReceipt_ClearsAnEarlierOverride()
    {
        var invoice = CreateDraft();
        invoice.LinkToGoodsReceipt(Guid.NewGuid(), Guid.NewGuid());
        invoice.OverrideMatch("reason", "manager", DateTimeOffset.UtcNow);

        invoice.LinkToGoodsReceipt(Guid.NewGuid(), Guid.NewGuid());

        Assert.False(invoice.IsMatchOverridden);
        Assert.Null(invoice.MatchOverrideReason);
        Assert.Null(invoice.MatchOverriddenBy);
    }
}
