using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.BankAccounts.Commands.CreateBankAccount;

public sealed record CreateBankAccountCommand(
    string Code,
    string Name,
    string BankName,
    string AccountNumber,
    Guid GlAccountId,
    string? Iban,
    string? Swift,
    Guid? CompanyId = null,
    string? CurrencyCode = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:bank-accounts:write";
}
