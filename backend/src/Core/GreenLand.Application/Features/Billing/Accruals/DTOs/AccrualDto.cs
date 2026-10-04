namespace GreenLand.Application.Features.Billing.Accruals.DTOs;

public sealed record AccrualDto(
    Guid Id,
    string Number,
    string Type,
    Guid AccrualAccountId,
    string AccrualAccountCode,
    string AccrualAccountName,
    Guid RecognitionAccountId,
    string RecognitionAccountCode,
    string RecognitionAccountName,
    decimal Amount,
    DateOnly EntryDate,
    string? Description,
    string Status,
    Guid JournalEntryId,
    Guid? ReversalJournalEntryId,
    Guid? CompanyId = null);
