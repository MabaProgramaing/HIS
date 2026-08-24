using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.CostCenters.Commands.CreateCostCenter;

public sealed record CreateCostCenterCommand(
    Guid FacilityId,
    string Code,
    string Name,
    string? ArabicName) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:cost-centers:write";
}
