using GreenLand.Domain.Common;

namespace GreenLand.Domain.Events.Billing;

// Facts other systems may want to hear about (spec §98 Webhooks). Each carries just enough to build a
// minimal integration event; the payment events carry only the id because a payment's total is not final
// until its allocations have been added, so the handler reads it once the change has been saved.

public sealed class SalesInvoicePostedDomainEvent(Guid salesInvoiceId, string number, Guid customerId, decimal amount, DateOnly invoiceDate)
    : IDomainEvent
{
    public Guid SalesInvoiceId { get; } = salesInvoiceId;

    public string Number { get; } = number;

    public Guid CustomerId { get; } = customerId;

    public decimal Amount { get; } = amount;

    public DateOnly InvoiceDate { get; } = invoiceDate;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

/// <summary>The balance reached zero, by payment or by credit note.</summary>
public sealed class SalesInvoicePaidDomainEvent(Guid salesInvoiceId, string number, Guid customerId, decimal amount) : IDomainEvent
{
    public Guid SalesInvoiceId { get; } = salesInvoiceId;

    public string Number { get; } = number;

    public Guid CustomerId { get; } = customerId;

    public decimal Amount { get; } = amount;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

public sealed class PurchaseInvoicePostedDomainEvent(Guid purchaseInvoiceId, string number, Guid supplierId, decimal amount, DateOnly invoiceDate)
    : IDomainEvent
{
    public Guid PurchaseInvoiceId { get; } = purchaseInvoiceId;

    public string Number { get; } = number;

    public Guid SupplierId { get; } = supplierId;

    public decimal Amount { get; } = amount;

    public DateOnly InvoiceDate { get; } = invoiceDate;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

public sealed class CustomerPaymentReceivedDomainEvent(Guid customerPaymentId) : IDomainEvent
{
    public Guid CustomerPaymentId { get; } = customerPaymentId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}

public sealed class SupplierPaymentMadeDomainEvent(Guid supplierPaymentId) : IDomainEvent
{
    public Guid SupplierPaymentId { get; } = supplierPaymentId;

    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
