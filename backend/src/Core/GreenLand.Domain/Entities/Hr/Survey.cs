using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// A structured employee survey (spec §199) -- Engagement/Pulse/Exit/TrainingFeedback/EmployeeExperience,
/// with real anonymity support where the spec asks for it ("allow anonymity where appropriate"). Anonymity
/// is enforced where it actually matters: <see cref="SurveyResponse.RespondingEmployeeId"/> is guarded to
/// stay null for every response to an <see cref="IsAnonymous"/> survey (see
/// SubmitSurveyResponseCommandHandler), not merely a nullable column nobody checks.
/// </summary>
public sealed class Survey : AuditableEntity
{
    public string Title { get; private set; } = null!;

    public SurveyType SurveyType { get; private set; }

    public bool IsAnonymous { get; private set; }

    public SurveyStatus Status { get; private set; }

    public DateTimeOffset? OpensAt { get; private set; }

    public DateTimeOffset? ClosesAt { get; private set; }

    private Survey()
    {
    }

    public static Survey Create(string title, SurveyType surveyType, bool isAnonymous, DateTimeOffset? opensAt, DateTimeOffset? closesAt)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Survey title is required.", nameof(title));

        if (opensAt is not null && closesAt is not null && closesAt < opensAt)
            throw new ArgumentException("Closes-at cannot be before opens-at.", nameof(closesAt));

        return new Survey
        {
            Title = title.Trim(),
            SurveyType = surveyType,
            IsAnonymous = isAnonymous,
            Status = SurveyStatus.Draft,
            OpensAt = opensAt,
            ClosesAt = closesAt
        };
    }

    public void Publish()
    {
        if (Status != SurveyStatus.Draft)
            throw new InvalidOperationException("Only a draft survey can be published.");

        Status = SurveyStatus.Active;
    }

    public void Close()
    {
        if (Status != SurveyStatus.Active)
            throw new InvalidOperationException("Only an active survey can be closed.");

        Status = SurveyStatus.Closed;
    }
}
