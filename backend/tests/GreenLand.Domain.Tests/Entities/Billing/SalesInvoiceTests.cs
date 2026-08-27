using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

public class SalesInvoiceTests
{
    private static SalesInvoice CreateDraft(decimal amount = 100m) =>
        SalesInvoice.Create(
            id => $"INV-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow),
            Guid.NewGuid(), Guid.NewGuid(), amount);

    [Fact]
    public void Create_StartsInDraftStatus()
    {
        var invoice = CreateDraft();

        Assert.Equal(SalesInvoiceStatus.Draft, invoice.Status);
        Assert.Null(invoice.JournalEntryId);
    }

    [Fact]
    public void Create_WithZeroAmount_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            SalesInvoice.Create(id => $"INV-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), Guid.NewGuid(), Guid.NewGuid(), 0m));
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
