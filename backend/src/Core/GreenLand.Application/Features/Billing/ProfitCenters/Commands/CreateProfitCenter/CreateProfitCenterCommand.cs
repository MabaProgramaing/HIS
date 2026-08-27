using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.ProfitCenters.Commands.CreateProfitCenter;

public sealed record CreateProfitCenterCommand(string Code, string Name) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:profit-centers:write";
}
