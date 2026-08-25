using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.UpdateSuccessionCandidateAssessment;

public sealed record UpdateSuccessionCandidateAssessmentCommand(
    Guid Id,
    SuccessionReadinessLevel ReadinessLevel,
    PotentialRating PotentialRating,
    RiskLevel RetentionRisk,
    string? DevelopmentNeeds) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:succession-planning:write";
}
