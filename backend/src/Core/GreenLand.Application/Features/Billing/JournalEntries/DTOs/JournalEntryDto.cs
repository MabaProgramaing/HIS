using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.JournalEntries.DTOs;

public sealed record JournalEntryLineDto(
    Guid Id,
    Guid AccountId,
    string AccountCode,
    string AccountName,
    string? Description,
    string CurrencyCode,
    decimal ExchangeRate,
    decimal DebitAmount,
    decimal CreditAmount,
    decimal BaseCurrencyDebitAmount,
    decimal BaseCurrencyCreditAmount,
    Guid? CostCenterId,
    string? CostCenterCode,
    Guid? ProfitCenterId,
    string? ProfitCenterCode);

public sealed record JournalEntryDto(
    Guid Id,
    string Number,
    Guid FiscalPeriodId,
    DateOnly EntryDate,
    string? Description,
    JournalEntryStatus Status,
    string? SourceType,
    Guid? SourceId,
    Guid? ReversalOfJournalEntryId,
    Guid? ReversedByJournalEntryId,
    DateTimeOffset? PostedAt,
    IReadOnlyList<JournalEntryLineDto> Lines);

public sealed record JournalEntrySummaryDto(
    Guid Id,
    string Number,
    Guid FiscalPeriodId,
    DateOnly EntryDate,
    string? Description,
    JournalEntryStatus Status,
    decimal TotalDebit,
    decimal TotalCredit);
