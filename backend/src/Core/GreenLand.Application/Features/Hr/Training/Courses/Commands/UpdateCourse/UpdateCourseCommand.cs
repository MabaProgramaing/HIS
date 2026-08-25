using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Training.Courses.Commands.UpdateCourse;

public sealed record UpdateCourseCommand(
    Guid Id,
    string Name,
    TrainingCategory Category,
    string? Description,
    decimal? DurationHours,
    bool IsMandatory,
    int? ValidityMonths,
    Guid? PositionId,
    Guid? JobId,
    Guid? OrgUnitId,
    Guid? FacilityId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:training:write";
}
