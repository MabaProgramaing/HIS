using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Onboarding.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Onboarding.Commands.UpdateOnboardingTemplate;
[CrossFacilityByDesign(
    "FacilityId names the facility this record is written FOR, not a filter on a read. Scoping it would silently redirect the write to the caller's own site rather than narrow a result set, which is a different and worse failure than over-disclosure. Who may write for another facility is answered by the permission on this request.")]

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
