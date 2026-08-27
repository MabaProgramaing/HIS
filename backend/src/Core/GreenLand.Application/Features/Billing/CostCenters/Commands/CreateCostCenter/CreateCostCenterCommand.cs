using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.CostCenters.Commands.CreateCostCenter;

public sealed record CreateCostCenterCommand(string Code, string Name, Guid? ParentCostCenterId)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:cost-centers:write";
}
