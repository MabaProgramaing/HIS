namespace GreenLand.Application.Features.Billing.Reports.DTOs;

public sealed record AccountActivityLineDto(
    Guid JournalEntryId,
    string JournalEntryNumber,
    DateOnly EntryDate,
    string? Description,
    string Status,
    decimal Debit,
    decimal Credit,
    // The document that posted this line (spec §87) -- e.g. "SalesInvoice" -- or null for a hand-keyed
    // journal entry.
    string? SourceType,
    Guid? SourceId);

public sealed record AccountActivityDto(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    DateOnly From,
    DateOnly To,
    IReadOnlyList<AccountActivityLineDto> Lines,
    decimal TotalDebit,
    decimal TotalCredit);
