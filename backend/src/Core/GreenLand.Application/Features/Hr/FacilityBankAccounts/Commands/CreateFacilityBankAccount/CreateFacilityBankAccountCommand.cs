using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.FacilityBankAccounts.Commands.CreateFacilityBankAccount;

public sealed record CreateFacilityBankAccountCommand(
    Guid FacilityId,
    string BankName,
    string AccountNumber,
    string? Iban) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:facility-bank-accounts:write";
}
