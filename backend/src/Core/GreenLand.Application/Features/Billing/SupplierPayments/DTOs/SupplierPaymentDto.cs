namespace GreenLand.Application.Features.Billing.SupplierPayments.DTOs;

public sealed record SupplierPaymentDto(
    Guid Id,
    string Number,
    Guid SupplierId,
    string SupplierCode,
    string SupplierName,
    Guid PurchaseInvoiceId,
    string PurchaseInvoiceNumber,
    DateOnly PaymentDate,
    string? Description,
    Guid CashAccountId,
    decimal Amount,
    Guid JournalEntryId);
