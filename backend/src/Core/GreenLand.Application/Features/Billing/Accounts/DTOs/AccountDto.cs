using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Accounts.DTOs;

public sealed record AccountDto(
    Guid Id,
    string Code,
    string Name,
    AccountType Type,
    NormalBalance NormalBalance,
    bool IsPostingAccount,
    Guid? ParentAccountId,
    bool IsActive,
    bool IsCashAccount,
    CashFlowCategory? CashFlowCategory);
