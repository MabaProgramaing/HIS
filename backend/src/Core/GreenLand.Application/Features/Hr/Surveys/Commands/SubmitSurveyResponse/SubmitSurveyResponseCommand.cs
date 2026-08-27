using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Surveys.Commands.SubmitSurveyResponse;

public sealed record SubmitSurveyAnswerInput(Guid SurveyQuestionId, string? AnswerText, int? AnswerRating);

/// <summary>
/// <paramref name="RespondingEmployeeId"/> is only ever attached to a non-anonymous survey's response.
/// EssSubmitSurveyResponseCommand (the normal self-service entry point) knows this and only forwards the
/// caller's real resolved identity when the target survey isn't anonymous; this command itself still
/// enforces it independently -- see SubmitSurveyResponseCommandHandler's guard -- so nothing that calls
/// straight into this command (bypassing the ESS wrapper) can attach identity to an anonymous response.
/// </summary>
public sealed record SubmitSurveyResponseCommand(Guid SurveyId, Guid? RespondingEmployeeId, IReadOnlyList<SubmitSurveyAnswerInput> Answers)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:surveys:respond";
}
