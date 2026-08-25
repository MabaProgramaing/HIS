using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.CompleteOnboardingTask;

/// <summary>
/// <paramref name="ProvisionUserAccount"/> is the real hook for spec §96 "onboarding may automatically
/// provision accounts": when completing this task also completes the whole onboarding checklist (the
/// last task closes it out), optionally create+link an Identity account for the employee in the same
/// call. Off by default (fully backward compatible) and still requires HR to supply the credentials --
/// see <see cref="GreenLand.Application.Features.Hr.AccessManagement.Commands.ProvisionEmployeeUserAccount.ProvisionEmployeeUserAccountCommand"/>'s
/// doc comment for why this isn't auto-generated.
/// </summary>
public sealed record CompleteOnboardingTaskCommand(
    Guid Id,
    string? EvidenceNote,
    bool ProvisionUserAccount = false,
    string? UserAccountUsername = null,
    string? UserAccountPassword = null) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:onboarding:write";
}
