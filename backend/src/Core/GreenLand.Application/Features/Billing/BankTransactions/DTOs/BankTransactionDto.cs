namespace GreenLand.Application.Features.Billing.BankTransactions.DTOs;

public sealed record BankTransactionDto(
    Guid Id,
    string Number,
    Guid BankAccountId,
    string Type,
    decimal Amount,
    DateOnly TransactionDate,
    string? Description,
    Guid CounterpartyAccountId,
    string CounterpartyAccountCode,
    string CounterpartyAccountName,
    Guid JournalEntryId);
