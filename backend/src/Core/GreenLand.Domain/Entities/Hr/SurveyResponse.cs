using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// One employee's submission of a <see cref="Survey"/> (spec §199). <see cref="RespondingEmployeeId"/> is
/// nullable by design -- for an anonymous survey it must genuinely stay null, a rule enforced by
/// SubmitSurveyResponseCommandHandler's guard, not by this entity alone (the entity has no way to see its
/// parent survey's <see cref="Survey.IsAnonymous"/> flag without a lookup the handler already has to do).
/// </summary>
public sealed class SurveyResponse : AuditableEntity
{
    public Guid SurveyId { get; private set; }

    public Guid? RespondingEmployeeId { get; private set; }

    public DateTimeOffset SubmittedAt { get; private set; }

    private SurveyResponse()
    {
    }

    public static SurveyResponse Create(Guid surveyId, Guid? respondingEmployeeId, DateTimeOffset submittedAt)
    {
        if (surveyId == Guid.Empty)
            throw new ArgumentException("Survey is required.", nameof(surveyId));

        return new SurveyResponse
        {
            SurveyId = surveyId,
            RespondingEmployeeId = respondingEmployeeId,
            SubmittedAt = submittedAt
        };
    }
}
