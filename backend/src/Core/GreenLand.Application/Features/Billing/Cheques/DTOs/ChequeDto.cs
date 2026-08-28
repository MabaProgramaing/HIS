namespace GreenLand.Application.Features.Billing.Cheques.DTOs;

public sealed record ChequeDto(
    Guid Id,
    string Number,
    string ChequeNumber,
    string Direction,
    Guid BankAccountId,
    string BankAccountCode,
    string BankAccountName,
    string CounterpartyName,
    decimal Amount,
    DateOnly IssueDate,
    DateOnly? DueDate,
    Guid OffsetAccountId,
    string OffsetAccountCode,
    string OffsetAccountName,
    string? Description,
    string Status,
    Guid? JournalEntryId,
    Guid? ReversalJournalEntryId);
