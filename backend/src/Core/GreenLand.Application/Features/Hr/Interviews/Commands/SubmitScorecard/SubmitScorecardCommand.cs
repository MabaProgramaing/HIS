using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Interviews.Commands.SubmitScorecard;

public sealed record SubmitScorecardCommand(
    Guid InterviewId,
    Guid EmployeeId,
    int? TechnicalScore,
    int? BehavioralScore,
    int? ClinicalScore,
    int? OverallScore,
    string? Comments,
    InterviewRecommendation Recommendation) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:interviews:write";
}
