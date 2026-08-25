using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Training.Courses.Commands.CreateCourse;

public sealed record CreateCourseCommand(
    string Code,
    string Name,
    TrainingCategory Category,
    string? Description,
    decimal? DurationHours,
    bool IsMandatory,
    int? ValidityMonths,
    Guid? PositionId,
    Guid? JobId,
    Guid? OrgUnitId,
    Guid? FacilityId) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:training:write";
}
