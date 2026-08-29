using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.Reviews.Commands.SubmitSelfAssessment;

/// <summary>Not exposed on any HR-facing controller route -- only <c>EssSubmitMyPerformanceReviewSelfAssessmentCommand</c>
/// calls this handler directly (bypassing the permission pipeline, ownership already checked there), since a
/// self-assessment can only ever be the reviewed employee's own words.</summary>
public sealed record SubmitSelfAssessmentCommand(
    Guid Id,
    decimal SelfGoalsScore,
    decimal SelfCompetenciesScore,
    decimal SelfBehaviorScore,
    decimal SelfAttendanceScore,
    string? SelfComments) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:performance-reviews:write";
}
