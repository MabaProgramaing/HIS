using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.FacilityBankAccounts.Commands.SetFacilityBankAccountActive;

public sealed record SetFacilityBankAccountActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:facility-bank-accounts:write";
}
