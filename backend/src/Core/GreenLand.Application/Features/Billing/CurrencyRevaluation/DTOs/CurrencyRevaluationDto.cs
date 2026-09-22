namespace GreenLand.Application.Features.Billing.CurrencyRevaluation.DTOs;

public sealed record CurrencyRevaluationDto(
    Guid Id,
    Guid AccountId,
    string AccountCode,
    string AccountName,
    string CurrencyCode,
    DateOnly PeriodEndDate,
    decimal ForeignBalance,
    decimal RateUsed,
    decimal AdjustmentAmount,
    Guid JournalEntryId);
