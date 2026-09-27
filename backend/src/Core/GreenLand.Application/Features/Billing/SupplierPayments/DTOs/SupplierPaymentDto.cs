namespace GreenLand.Application.Features.Billing.SupplierPayments.DTOs;

public sealed record SupplierPaymentAllocationDto(Guid PurchaseInvoiceId, string PurchaseInvoiceNumber, decimal Amount);

public sealed record SupplierPaymentDto(
    Guid Id,
    string Number,
    Guid SupplierId,
    string SupplierCode,
    string SupplierName,
    Guid FiscalPeriodId,
    DateOnly PaymentDate,
    string? Description,
    Guid CashAccountId,
    decimal Amount,
    decimal UnappliedAmount,
    decimal RemainingCredit,
    Guid JournalEntryId,
    string Status,
    IReadOnlyList<SupplierPaymentAllocationDto> Allocations,
    string? PaymentReference,
    string? CurrencyCode = null,
    decimal ExchangeRate = 1m,
    decimal RealizedExchangeDifference = 0m,
    Guid? CompanyId = null,
    Guid? BranchId = null);
