namespace GreenLand.Application.Features.Billing.BankReconciliations.DTOs;

public sealed record BankAccountUnreconciledDto(
    Guid BankAccountId, string BankAccountCode, string BankAccountName, int UnmatchedTransactionCount, decimal UnmatchedAmount);

public sealed record BankUnreconciledSummaryDto(
    IReadOnlyList<BankAccountUnreconciledDto> Accounts, int TotalUnmatchedTransactionCount, decimal TotalUnmatchedAmount);
