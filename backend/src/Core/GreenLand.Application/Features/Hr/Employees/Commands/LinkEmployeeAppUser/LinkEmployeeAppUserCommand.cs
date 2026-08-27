using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Employees.Commands.LinkEmployeeAppUser;

/// <summary>Links (or unlinks, with null) an employee to their AppUser login identity — the org data workflow routing resolves managers through.</summary>
public sealed record LinkEmployeeAppUserCommand(Guid EmployeeId, Guid? AppUserId)
    : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:employees:write";
}
