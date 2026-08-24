using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.OrgUnits.Commands.UpdateOrgUnit;

public sealed record UpdateOrgUnitCommand(
    Guid Id,
    string Name,
    OrgUnitType Type,
    Guid? CostCenterId,
    string? ArabicName) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:org-units:write";
}
