using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.FacilityBankAccounts.Commands.SetFacilityBankAccountActive;

public sealed record SetFacilityBankAccountActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "hr:facility-bank-accounts:write";

    public string EntityName => "FacilityBankAccount";

    public string? EntityId => Id.ToString();
}
