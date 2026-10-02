namespace GreenLand.Application.Features.Billing.Tax.DTOs;

public sealed record TaxCodeDto(Guid Id, string Code, string Name, decimal Rate, DateOnly EffectiveFrom, DateOnly? EffectiveTo, bool IsActive);

public sealed record TaxTransactionDto(
    Guid Id,
    Guid TaxCodeId,
    string TaxCodeCode,
    string Direction,
    DateOnly TransactionDate,
    decimal TaxableAmount,
    decimal RateApplied,
    decimal TaxAmount,
    Guid FiscalPeriodId,
    Guid JournalEntryId,
    string? Description,
    bool IsReversal,
    int? SourceLineNumber);

/// <summary>Taxable totals are net of credit/debit notes and returns; the zero-rated figures are the taxable value
/// of supplies charged at a 0% rate, which returns declare separately even though no tax is due on them.</summary>
public sealed record TaxSummaryDto(
    decimal TotalOutputTax,
    decimal TotalInputTax,
    decimal NetTaxPayable,
    decimal TotalOutputTaxable,
    decimal TotalInputTaxable,
    decimal ZeroRatedOutputTaxable,
    decimal ZeroRatedInputTaxable);
