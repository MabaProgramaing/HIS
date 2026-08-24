using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.OrgUnits.Commands.CreateOrgUnit;

public sealed record CreateOrgUnitCommand(
    Guid FacilityId,
    string Code,
    string Name,
    OrgUnitType Type,
    Guid? ParentId,
    Guid? CostCenterId,
    string? ArabicName) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:org-units:write";
}
