using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>The AP mirror of <see cref="CustomerPayment"/> -- a payment made against one
/// <see cref="PurchaseInvoice"/>, full-amount only, recorded and posted in the same handler call.</summary>
public sealed class SupplierPayment : AuditableEntity
{
    public string Number { get; private set; } = null!;

    public Guid SupplierId { get; private set; }

    public Guid PurchaseInvoiceId { get; private set; }

    public Guid FiscalPeriodId { get; private set; }

    public DateOnly PaymentDate { get; private set; }

    public string? Description { get; private set; }

    public Guid CashAccountId { get; private set; }

    public decimal Amount { get; private set; }

    public Guid JournalEntryId { get; private set; }

    private SupplierPayment()
    {
    }

    public static SupplierPayment Create(
        Func<Guid, string> numberFactory,
        Guid supplierId,
        Guid purchaseInvoiceId,
        Guid fiscalPeriodId,
        DateOnly paymentDate,
        Guid cashAccountId,
        decimal amount,
        Guid journalEntryId,
        string? description = null)
    {
        ArgumentNullException.ThrowIfNull(numberFactory);

        if (supplierId == Guid.Empty)
            throw new ArgumentException("Supplier is required.", nameof(supplierId));

        if (purchaseInvoiceId == Guid.Empty)
            throw new ArgumentException("Purchase invoice is required.", nameof(purchaseInvoiceId));

        if (fiscalPeriodId == Guid.Empty)
            throw new ArgumentException("Fiscal period is required.", nameof(fiscalPeriodId));

        if (cashAccountId == Guid.Empty)
            throw new ArgumentException("Cash account is required.", nameof(cashAccountId));

        if (amount <= 0)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount must be greater than zero.");

        if (journalEntryId == Guid.Empty)
            throw new ArgumentException("Journal entry is required.", nameof(journalEntryId));

        var payment = new SupplierPayment
        {
            SupplierId = supplierId,
            PurchaseInvoiceId = purchaseInvoiceId,
            FiscalPeriodId = fiscalPeriodId,
            PaymentDate = paymentDate,
            Description = description?.Trim(),
            CashAccountId = cashAccountId,
            Amount = amount,
            JournalEntryId = journalEntryId
        };

        var number = numberFactory(payment.Id);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Payment number is required.", nameof(numberFactory));

        payment.Number = number.Trim();

        return payment;
    }
}
