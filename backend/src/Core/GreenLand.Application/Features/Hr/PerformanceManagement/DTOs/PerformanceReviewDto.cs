using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.PerformanceManagement.DTOs;

public sealed record PerformanceReviewDto(
    Guid Id,
    Guid EmployeeId,
    string EmployeeName,
    Guid CycleId,
    string CycleName,
    Guid ReviewerId,
    string ReviewerName,
    string ReviewType,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    string Status,
    decimal? GoalsScore,
    decimal? CompetenciesScore,
    decimal? BehaviorScore,
    decimal? AttendanceScore,
    decimal? OverallScore,
    string? ManagerComments,
    string? EmployeeComments,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? AcknowledgedAt,
    DateTimeOffset CreatedAt,
    decimal? SelfGoalsScore,
    decimal? SelfCompetenciesScore,
    decimal? SelfBehaviorScore,
    decimal? SelfAttendanceScore,
    string? SelfAssessmentComments,
    bool SelfAssessmentSkipped,
    DateTimeOffset? SelfAssessmentSubmittedAt,
    DateTimeOffset? CalibrationCompletedAt)
{
    /// <summary>P1 gap-analysis finding: manager comments/scores had no role/stage-based visibility
    /// restriction -- an employee viewing their own review via ESS (<c>EssListMyPerformanceReviewsQueryHandler</c>)
    /// saw the manager's private, still-editable draft scores and comments before the manager ever
    /// submitted the review. This is a stage gate, not a permission tier (there is no "see draft
    /// reviews" permission that would make sense here): the review's own <see cref="Status"/> already
    /// encodes exactly when it stops being the manager's private draft, so that is what gates visibility.</summary>
    public PerformanceReviewDto WithDraftDetailsMaskedForEmployee()
    {
        if (Status is not (nameof(PerformanceReviewStatus.Draft) or nameof(PerformanceReviewStatus.InProgress)))
            return this;

        return this with
        {
            GoalsScore = null,
            CompetenciesScore = null,
            BehaviorScore = null,
            AttendanceScore = null,
            OverallScore = null,
            ManagerComments = null,
        };
    }
}
