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
    public void MarkPaid_FromPosted_Succeeds()
    {
        var invoice = CreateDraft();
        invoice.MarkPosted(Guid.NewGuid());
        var paymentId = Guid.NewGuid();

        invoice.MarkPaid(paymentId);

        Assert.Equal(SalesInvoiceStatus.Paid, invoice.Status);
        Assert.Equal(paymentId, invoice.PaymentId);
    }

    [Fact]
    public void MarkPaid_FromDraft_Throws()
    {
        var invoice = CreateDraft();

        Assert.Throws<InvalidOperationException>(() => invoice.MarkPaid(Guid.NewGuid()));
    }

    [Fact]
    public void MarkPaid_Twice_Throws()
    {
        var invoice = CreateDraft();
        invoice.MarkPosted(Guid.NewGuid());
        invoice.MarkPaid(Guid.NewGuid());

        Assert.Throws<InvalidOperationException>(() => invoice.MarkPaid(Guid.NewGuid()));
    }
}
