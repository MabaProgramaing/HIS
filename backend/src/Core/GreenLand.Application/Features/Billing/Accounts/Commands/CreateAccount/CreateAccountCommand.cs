using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Accounts.Commands.CreateAccount;

public sealed record CreateAccountCommand(
    string Code, string Name, AccountType Type, bool IsPostingAccount, Guid? ParentAccountId,
    bool IsCashAccount = false, CashFlowCategory? CashFlowCategory = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:accounts:write";
}
