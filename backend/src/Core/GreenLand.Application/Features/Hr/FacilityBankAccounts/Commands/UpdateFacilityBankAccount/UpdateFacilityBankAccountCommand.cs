using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.FacilityBankAccounts.Commands.UpdateFacilityBankAccount;

public sealed record UpdateFacilityBankAccountCommand(
    Guid Id,
    string BankName,
    string AccountNumber,
    string? Iban) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:facility-bank-accounts:write";
}
