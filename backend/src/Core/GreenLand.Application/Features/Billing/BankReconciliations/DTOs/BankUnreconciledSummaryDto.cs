namespace GreenLand.Application.Features.Billing.BankReconciliations.DTOs;

/// <summary><see cref="UnmatchedAmount"/> is null for a caller without View Bank Balance (spec §61); the count
/// alone isn't a balance.</summary>
public sealed record BankAccountUnreconciledDto(
    Guid BankAccountId, string BankAccountCode, string BankAccountName, int UnmatchedTransactionCount, decimal? UnmatchedAmount);

public sealed record BankUnreconciledSummaryDto(
    IReadOnlyList<BankAccountUnreconciledDto> Accounts, int TotalUnmatchedTransactionCount, decimal? TotalUnmatchedAmount);
