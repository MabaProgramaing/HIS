namespace GreenLand.Application.Features.Billing.BankReconciliations.DTOs;

public sealed record BankStatementLineDto(
    Guid Id,
    DateOnly TransactionDate,
    string? Description,
    decimal Amount,
    string? ReferenceNumber,
    Guid? MatchedBankTransactionId,
    string? MatchedBankTransactionNumber,
    string? MatchedBankTransactionType);

public sealed record UnmatchedBankTransactionDto(
    Guid Id,
    string Number,
    string Type,
    decimal Amount,
    DateOnly TransactionDate,
    string? Description);

public sealed record BankReconciliationDto(
    Guid Id,
    Guid BankAccountId,
    string BankAccountCode,
    string BankAccountName,
    DateOnly StatementDate,
    decimal StatementEndingBalance,
    string Status,
    IReadOnlyList<BankStatementLineDto> StatementLines,
    IReadOnlyList<UnmatchedBankTransactionDto> UnmatchedTransactions,
    decimal BookBalance,
    decimal AdjustedBankBalance,
    decimal Difference);

public sealed record BankReconciliationSummaryDto(
    Guid Id,
    Guid BankAccountId,
    DateOnly StatementDate,
    decimal StatementEndingBalance,
    string Status);
