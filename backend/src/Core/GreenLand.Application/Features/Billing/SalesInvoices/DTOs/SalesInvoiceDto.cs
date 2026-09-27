using GreenLand.Application.Features.Billing.Discounts.DTOs;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.SalesInvoices.DTOs;

public sealed record SalesInvoiceLineDto(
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
    Guid RevenueAccountId,
    Guid? TaxCodeId,
    Guid? TaxGroupId,
    decimal TaxAmount,
    decimal LineTotal,
    InvoiceLineDiscountDto Discount);

/// <param name="Amount">The grand total: <paramref name="Subtotal"/> - <paramref name="DiscountTotal"/> + <paramref name="TaxTotal"/>.</param>
/// <param name="CurrencyCode">The transaction currency every amount above is in (spec §44); null means the base currency.</param>
/// <param name="BaseAmount">What the invoice was booked at in the base currency; null until it posts.</param>
/// <param name="BaseBalance">The open balance at the invoice's own rate, in the base currency -- what aging and
/// reconciliation add up; null until it posts.</param>
public sealed record SalesInvoiceDto(
    Guid Id,
    string Number,
    Guid CustomerId,
    string CustomerCode,
    string CustomerName,
    Guid FiscalPeriodId,
    DateOnly InvoiceDate,
    string? Description,
    Guid ReceivableAccountId,
    Guid RevenueAccountId,
    Guid? TaxAccountId,
    decimal Subtotal,
    decimal DiscountTotal,
    decimal TaxTotal,
    decimal Amount,
    decimal AmountPaid,
    decimal AmountCredited,
    decimal Balance,
    SalesInvoiceStatus Status,
    Guid? JournalEntryId,
    Guid? VoidJournalEntryId,
    Guid? SalespersonId,
    IReadOnlyList<SalesInvoiceLineDto> Lines,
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
    Guid? BranchId = null);
