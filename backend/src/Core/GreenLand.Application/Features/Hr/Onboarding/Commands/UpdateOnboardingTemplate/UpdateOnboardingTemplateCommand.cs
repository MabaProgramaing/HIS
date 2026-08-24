using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Onboarding.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.UpdateOnboardingTemplate;

public sealed record UpdateOnboardingTemplateCommand(
    Guid Id,
    string Name,
    string? Description,
    Guid? JobId,
    EmployeeType? EmployeeType,
    Guid? OrgUnitId,
    Guid? FacilityId,
    IReadOnlyList<OnboardingTemplateTaskInput> Tasks) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:onboarding:write";
}
