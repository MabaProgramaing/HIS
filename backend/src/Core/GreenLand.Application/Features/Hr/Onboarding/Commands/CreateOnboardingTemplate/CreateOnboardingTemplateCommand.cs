using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Onboarding.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.CreateOnboardingTemplate;

public sealed record CreateOnboardingTemplateCommand(
    string Name,
    string? Description,
    Guid? JobId,
    EmployeeType? EmployeeType,
    Guid? OrgUnitId,
    Guid? FacilityId,
    IReadOnlyList<OnboardingTemplateTaskInput> Tasks) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:onboarding:write";
}
