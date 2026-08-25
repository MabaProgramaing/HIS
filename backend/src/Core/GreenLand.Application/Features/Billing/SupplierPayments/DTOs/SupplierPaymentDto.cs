namespace GreenLand.Application.Features.Billing.SupplierPayments.DTOs;

public sealed record SupplierPaymentAllocationDto(Guid PurchaseInvoiceId, string PurchaseInvoiceNumber, decimal Amount);

public sealed record SupplierPaymentDto(
    Guid Id,
    string Number,
    Guid SupplierId,
    string SupplierCode,
    string SupplierName,
    DateOnly PaymentDate,
    string? Description,
    Guid CashAccountId,
    decimal Amount,
    Guid JournalEntryId,
    IReadOnlyList<SupplierPaymentAllocationDto> Allocations);
