using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Commands.CompleteOccupationalHealthAssessment;

public sealed record CompleteOccupationalHealthAssessmentCommand(
    Guid Id,
    FitnessForWorkStatus FitnessStatus,
    string ConductedBy,
    string? RestrictionDetails,
    DateOnly? RestrictionStartDate,
    DateOnly? RestrictionEndDate,
    DateOnly? NextAssessmentDueDate) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:occupational-health:write";
}
