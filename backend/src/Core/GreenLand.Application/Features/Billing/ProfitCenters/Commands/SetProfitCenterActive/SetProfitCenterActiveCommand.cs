using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.ProfitCenters.Commands.SetProfitCenterActive;

public sealed record SetProfitCenterActiveCommand(Guid Id, bool IsActive) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:profit-centers:write";
}
