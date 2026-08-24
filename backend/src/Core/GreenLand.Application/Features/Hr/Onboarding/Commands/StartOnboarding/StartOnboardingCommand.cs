using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.StartOnboarding;

/// <summary>If <see cref="TemplateId"/> is omitted, the handler auto-selects the most specific active
/// template whose scope (Job/Employee Type/Org Unit/Facility) matches the employee (spec §18).</summary>
public sealed record StartOnboardingCommand(Guid EmployeeId, Guid? TemplateId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:onboarding:write";
}
