using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.OrgUnits.Commands.MoveOrgUnit;

public sealed record MoveOrgUnitCommand(Guid Id, Guid? NewParentId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:org-units:write";
}
