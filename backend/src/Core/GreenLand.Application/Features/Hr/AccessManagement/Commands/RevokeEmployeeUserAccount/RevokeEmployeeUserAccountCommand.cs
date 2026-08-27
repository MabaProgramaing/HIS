using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.AccessManagement.Commands.RevokeEmployeeUserAccount;

/// <summary>
/// HR-triggered access revocation (spec §96 "termination must trigger account revocation"). Deliberately
/// NOT auto-wired to <c>Employee.ChangeStatus</c> or any termination event -- full Offboarding (spec
/// §97) is Phase 14 and not yet built, so there is no real termination workflow to hook this into
/// honestly. This is the explicit action HR takes today; wiring it to an automatic trigger is a
/// Phase-14 handoff item (see the Phase 13 roadmap note), not faked here.
/// </summary>
public sealed record RevokeEmployeeUserAccountCommand(Guid EmployeeId) : ICommand, IRequirePermission
{
    public string PermissionCode => "hr:access-management:write";
}
