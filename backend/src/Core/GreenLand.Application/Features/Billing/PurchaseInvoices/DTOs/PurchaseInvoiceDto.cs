using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.PurchaseInvoices.DTOs;

public sealed record PurchaseInvoiceLineDto(
    Guid Id,
    int LineNumber,
    Guid? ItemId,
    string? ItemCode,
    string? ItemName,
    string? Description,
    decimal Quantity,
    decimal UnitPrice,
    InvoiceDiscountType? DiscountType,
    decimal DiscountValue,
    decimal DiscountAmount,
    decimal NetAmount,
    Guid ExpenseAccountId,
    Guid? TaxCodeId,
    Guid? TaxGroupId,
    decimal TaxAmount,
    decimal LineTotal);

/// <param name="Amount">The grand total: <paramref name="Subtotal"/> - <paramref name="DiscountTotal"/> + <paramref name="TaxTotal"/>.</param>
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
    Guid? TaxAccountId,
    decimal Subtotal,
    decimal DiscountTotal,
    decimal TaxTotal,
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
    string? SupplierInvoiceNumber,
    IReadOnlyList<PurchaseInvoiceLineDto> Lines);
