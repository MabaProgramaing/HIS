namespace GreenLand.Application.Features.Billing.PettyCash.DTOs;

public sealed record PettyCashFundDto(
    Guid Id,
    string Code,
    string Name,
    string CustodianName,
    Guid FundAccountId,
    string FundAccountCode,
    string FundAccountName,
    decimal ImprestAmount,
    bool IsActive,
    Guid? CompanyId = null);

public sealed record PettyCashTransactionDto(
    Guid Id,
    string Number,
    Guid FundId,
    string Type,
    decimal Amount,
    DateOnly TransactionDate,
    string? Description,
    Guid? ExpenseAccountId,
    string? ExpenseAccountCode,
    string? ExpenseAccountName,
    Guid? CounterpartyAccountId,
    string? CounterpartyAccountCode,
    string? CounterpartyAccountName,
    Guid? JournalEntryId,
    Guid? ReplenishmentTransactionId,
    bool IsOutstanding);
