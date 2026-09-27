using GreenLand.Application.Features.Billing.Discounts.DTOs;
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
    decimal LineTotal,
    InvoiceLineDiscountDto Discount);

/// <param name="Amount">The grand total: <paramref name="Subtotal"/> - <paramref name="DiscountTotal"/> + <paramref name="TaxTotal"/>.</param>
/// <param name="CurrencyCode">The transaction currency every amount is in (spec §44); null means the base currency.</param>
/// <param name="BaseAmount">What the invoice was booked at in the base currency; null until it posts.</param>
/// <param name="BaseBalance">The open balance at the invoice's own rate, in the base currency; null until it posts.</param>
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
    IReadOnlyList<PurchaseInvoiceLineDto> Lines,
    Guid? ContractId,
    Guid? DiscountRuleSetId,
    string? DiscountRuleSetCode,
    InvoiceDiscountType? HeaderDiscountType,
    decimal HeaderDiscountValue,
    string? CurrencyCode = null,
    decimal ExchangeRate = 1m,
    DateOnly? ExchangeRateDate = null,
    ExchangeRateSource? ExchangeRateSource = null,
    decimal? BaseAmount = null,
    decimal? BaseBalance = null,
    Guid? CompanyId = null,
    Guid? LandedCostAllocationId = null,
    Guid? BranchId = null);
