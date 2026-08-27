using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Surveys.Commands.CreateSurvey;

public sealed record CreateSurveyQuestionInput(string Text, SurveyQuestionType QuestionType, int DisplayOrder);

/// <summary>Creates a survey together with its questions in one call -- a lean form-builder, not a
/// generic question-authoring workflow (spec §199 needs neither).</summary>
public sealed record CreateSurveyCommand(
    string Title,
    SurveyType SurveyType,
    bool IsAnonymous,
    DateTimeOffset? OpensAt,
    DateTimeOffset? ClosesAt,
    IReadOnlyList<CreateSurveyQuestionInput> Questions) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:surveys:write";
}
