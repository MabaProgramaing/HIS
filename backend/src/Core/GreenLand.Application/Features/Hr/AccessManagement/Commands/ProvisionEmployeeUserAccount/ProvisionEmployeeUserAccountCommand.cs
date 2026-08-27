using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.AccessManagement.Commands.ProvisionEmployeeUserAccount;

/// <summary>
/// HR-admin action creating a brand-new Identity account for an employee and linking it in one step
/// (spec §96 "onboarding may automatically provision accounts"). Username/password are still
/// HR-supplied rather than auto-generated: this codebase has no notification/email engine yet to
/// generate and safely deliver credentials, so silently auto-provisioning would leave HR with no way
/// to hand the employee their password -- see the Phase 13 roadmap note.
/// </summary>
public sealed record ProvisionEmployeeUserAccountCommand(
    Guid EmployeeId, string Username, string Password) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:access-management:write";
}
