using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Accounts.Commands.SetAccountActive;

public sealed record SetAccountActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:accounts:write";
}
