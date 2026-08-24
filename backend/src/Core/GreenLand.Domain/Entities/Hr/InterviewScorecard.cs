using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>One panelist's structured scoring of an <see cref="Interview"/> -- one row per panel member, enabling the "structured comparison between candidates" the spec calls for (§14).</summary>
public sealed class InterviewScorecard : AuditableEntity
{
    public Guid InterviewId { get; private set; }

    public Guid EmployeeId { get; private set; }

    public int? TechnicalScore { get; private set; }

    public int? BehavioralScore { get; private set; }

    public int? ClinicalScore { get; private set; }

    public int? OverallScore { get; private set; }

    public string? Comments { get; private set; }

    public InterviewRecommendation Recommendation { get; private set; }

    public DateTimeOffset SubmittedAt { get; private set; }

    private InterviewScorecard()
    {
    }

    public static InterviewScorecard Create(
        Guid interviewId, Guid employeeId, int? technicalScore, int? behavioralScore, int? clinicalScore,
        int? overallScore, string? comments, InterviewRecommendation recommendation, DateTimeOffset submittedAt)
    {
        if (interviewId == Guid.Empty)
            throw new ArgumentException("Interview is required.", nameof(interviewId));

        if (employeeId == Guid.Empty)
            throw new ArgumentException("Employee is required.", nameof(employeeId));

        foreach (var score in new[] { technicalScore, behavioralScore, clinicalScore, overallScore })
        {
            if (score is < 0 or > 100)
                throw new ArgumentException("Scores must be between 0 and 100.", nameof(technicalScore));
        }

        return new InterviewScorecard
        {
            InterviewId = interviewId,
            EmployeeId = employeeId,
            TechnicalScore = technicalScore,
            BehavioralScore = behavioralScore,
            ClinicalScore = clinicalScore,
            OverallScore = overallScore,
            Comments = string.IsNullOrWhiteSpace(comments) ? null : comments.Trim(),
            Recommendation = recommendation,
            SubmittedAt = submittedAt
        };
    }
}
