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
    string? Description);

public sealed record TaxSummaryDto(decimal TotalOutputTax, decimal TotalInputTax, decimal NetTaxPayable);
