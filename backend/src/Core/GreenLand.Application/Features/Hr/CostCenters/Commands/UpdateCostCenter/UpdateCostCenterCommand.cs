using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CostCenters.Commands.UpdateCostCenter;

public sealed record UpdateCostCenterCommand(Guid Id, string Name, string? ArabicName) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:cost-centers:write";
}
