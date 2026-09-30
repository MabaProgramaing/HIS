using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Events.Billing;

namespace GreenLand.Domain.Tests.Entities.Billing;

/// <summary>What a subscriber to Billing events (spec §98) is told, and -- as important -- when it is not.</summary>
public class BillingDomainEventsTests
{
    private static SalesInvoice SalesDraft(decimal amount = 100m)
    {
        var invoice = SalesInvoice.Create(
            id => $"INV-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 9, 21),
            Guid.NewGuid(), Guid.NewGuid());
        invoice.SetLines([new InvoiceLineDraft(null, "Services", 1m, amount)]);
        return invoice;
    }

    [Fact]
    public void PostingASalesInvoice_RaisesOneEventCarryingItsFacts()
    {
        var invoice = SalesDraft(250m);

        Assert.Empty(invoice.DomainEvents);

        invoice.MarkPosted(Guid.NewGuid());

        var raised = Assert.IsType<SalesInvoicePostedDomainEvent>(Assert.Single(invoice.DomainEvents));
        Assert.Equal(invoice.Id, raised.SalesInvoiceId);
        Assert.Equal(invoice.Number, raised.Number);
        Assert.Equal(invoice.CustomerId, raised.CustomerId);
        Assert.Equal(250m, raised.Amount);
        Assert.Equal(new DateOnly(2026, 9, 21), raised.InvoiceDate);
    }

    [Fact]
    public void APostThatIsRefused_RaisesNothing()
    {
        var invoice = SalesDraft();
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ClearDomainEvents();

        Assert.Throws<InvalidOperationException>(() => invoice.MarkPosted(Guid.NewGuid()));

        Assert.Empty(invoice.DomainEvents);
    }

    [Fact]
    public void APartialPayment_IsNotPaid_ButTheLastOneIs()
    {
        var invoice = SalesDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ClearDomainEvents();

        invoice.ApplyPayment(40m);
        Assert.Empty(invoice.DomainEvents);

        invoice.ApplyPayment(60m);

        var raised = Assert.IsType<SalesInvoicePaidDomainEvent>(Assert.Single(invoice.DomainEvents));
        Assert.Equal(invoice.Id, raised.SalesInvoiceId);
        Assert.Equal(100m, raised.Amount);
    }

    [Fact]
    public void ACreditNoteThatClearsTheBalance_CountsAsSettled()
    {
        var invoice = SalesDraft(100m);
        invoice.MarkPosted(Guid.NewGuid());
        invoice.ClearDomainEvents();

        invoice.ApplyCreditNote(100m);

        Assert.IsType<SalesInvoicePaidDomainEvent>(Assert.Single(invoice.DomainEvents));
    }

    [Fact]
    public void PostingAPurchaseInvoice_RaisesItsEvent()
    {
        var invoice = PurchaseInvoice.Create(
            id => $"PINV-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 9, 21),
            Guid.NewGuid(), Guid.NewGuid());
        invoice.SetLines([new InvoiceLineDraft(null, "Goods", 1m, 75m)]);

        invoice.MarkPosted(Guid.NewGuid());

        var raised = Assert.IsType<PurchaseInvoicePostedDomainEvent>(Assert.Single(invoice.DomainEvents));
        Assert.Equal(invoice.Id, raised.PurchaseInvoiceId);
        Assert.Equal(invoice.SupplierId, raised.SupplierId);
        Assert.Equal(75m, raised.Amount);
    }

    /// <summary>The event carries only the id: the total is not final until the allocations are added.</summary>
    [Fact]
    public void RecordingACustomerPayment_RaisesAnEventCarryingOnlyItsId()
    {
        var payment = CustomerPayment.Create(
            id => $"RCPT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 9, 21), Guid.NewGuid(), Guid.NewGuid());

        payment.AddAllocation(Guid.NewGuid(), 30m);

        var raised = Assert.IsType<CustomerPaymentReceivedDomainEvent>(Assert.Single(payment.DomainEvents));
        Assert.Equal(payment.Id, raised.CustomerPaymentId);
        Assert.Equal(30m, payment.Amount);
    }

    [Fact]
    public void RecordingASupplierPayment_RaisesItsEvent()
    {
        var payment = SupplierPayment.Create(
            id => $"PMT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 9, 21), Guid.NewGuid(), Guid.NewGuid());

        var raised = Assert.IsType<SupplierPaymentMadeDomainEvent>(Assert.Single(payment.DomainEvents));
        Assert.Equal(payment.Id, raised.SupplierPaymentId);
    }
}
