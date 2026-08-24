using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.AddSuccessionCandidate;

public sealed record AddSuccessionCandidateCommand(
    Guid PlanId,
    Guid EmployeeId,
    SuccessionReadinessLevel ReadinessLevel,
    PotentialRating PotentialRating,
    RiskLevel RetentionRisk,
    string? DevelopmentNeeds) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:succession-planning:write";
}
