using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Commands.ScheduleOccupationalHealthAssessment;

public sealed record ScheduleOccupationalHealthAssessmentCommand(
    Guid EmployeeId,
    OccupationalAssessmentType AssessmentType,
    DateOnly ScheduledDate,
    string? Notes) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:occupational-health:write";
}
