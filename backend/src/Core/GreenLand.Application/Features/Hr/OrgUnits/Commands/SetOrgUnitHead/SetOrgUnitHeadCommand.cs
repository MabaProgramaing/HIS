using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.OrgUnits.Commands.SetOrgUnitHead;

/// <summary>A null <see cref="EmployeeId"/> clears the current head; a non-null one assigns/reassigns it.</summary>
public sealed record SetOrgUnitHeadCommand(Guid Id, Guid? EmployeeId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:org-units:write";
}
