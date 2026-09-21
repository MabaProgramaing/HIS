using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.DTOs;

public sealed record PurchaseInvoiceDto(
    Guid Id,
    string Number,
    Guid SupplierId,
    string SupplierCode,
    string SupplierName,
    Guid FiscalPeriodId,
    DateOnly InvoiceDate,
    string? Description,
    Guid PayableAccountId,
    Guid ExpenseAccountId,
    decimal Amount,
    decimal AmountPaid,
    decimal AmountCredited,
    decimal Balance,
    PurchaseInvoiceStatus Status,
    Guid? JournalEntryId,
    Guid? VoidJournalEntryId,
    Guid? PurchaseInvoiceReferenceId,
    string MatchOutcome,
    string? MatchDetail,
    string? MatchOverrideReason,
    string? MatchOverriddenBy,
    string? SupplierInvoiceNumber);
