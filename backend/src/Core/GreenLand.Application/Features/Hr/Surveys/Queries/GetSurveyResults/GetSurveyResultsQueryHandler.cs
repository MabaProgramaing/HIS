using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Surveys.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Surveys.Queries.GetSurveyResults;

/// <summary>
/// Aggregates only, always. <see cref="SurveyResultsDto.IndividualResponses"/> is populated -- with real
/// employee attribution -- only when the survey is NOT <see cref="Survey.IsAnonymous"/>; for an anonymous
/// survey it is always left null, so this endpoint can never expose which employee gave which answer no
/// matter what the caller asks for.
/// </summary>
public sealed class GetSurveyResultsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetSurveyResultsQuery, Result<SurveyResultsDto>>
{
    public async Task<Result<SurveyResultsDto>> Handle(GetSurveyResultsQuery request, CancellationToken cancellationToken)
    {
        var survey = await dbContext.Surveys.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.SurveyId, cancellationToken);

        if (survey is null)
            return Result.Failure<SurveyResultsDto>(Error.NotFound("Survey.NotFound", $"Survey '{request.SurveyId}' was not found."));

        var questions = await dbContext.SurveyQuestions.AsNoTracking()
            .Where(q => q.SurveyId == request.SurveyId)
            .OrderBy(q => q.DisplayOrder)
            .ToListAsync(cancellationToken);

        var responses = await dbContext.SurveyResponses.AsNoTracking()
            .Where(r => r.SurveyId == request.SurveyId)
            .Select(r => new { r.Id, r.RespondingEmployeeId, r.SubmittedAt })
            .ToListAsync(cancellationToken);

        var responseIds = responses.Select(r => r.Id).ToList();

        var answers = await dbContext.SurveyAnswers.AsNoTracking()
            .Where(a => responseIds.Contains(a.SurveyResponseId))
            .ToListAsync(cancellationToken);

        var questionResults = questions
            .Select(q =>
            {
                var questionAnswers = answers.Where(a => a.SurveyQuestionId == q.Id).ToList();

                double? averageRating = q.QuestionType == SurveyQuestionType.Rating1To5 && questionAnswers.Count > 0
                    ? questionAnswers.Where(a => a.AnswerRating is not null).Average(a => a.AnswerRating!.Value)
                    : null;

                int? yesCount = q.QuestionType == SurveyQuestionType.YesNo
                    ? questionAnswers.Count(a => string.Equals(a.AnswerText, "Yes", StringComparison.OrdinalIgnoreCase))
                    : null;

                int? noCount = q.QuestionType == SurveyQuestionType.YesNo
                    ? questionAnswers.Count(a => string.Equals(a.AnswerText, "No", StringComparison.OrdinalIgnoreCase))
                    : null;

                return new SurveyQuestionResultDto(q.Id, q.Text, q.QuestionType.ToString(), questionAnswers.Count, averageRating, yesCount, noCount);
            })
            .ToList();

        IReadOnlyList<SurveyIndividualResponseDto>? individualResponses = null;

        if (!survey.IsAnonymous)
        {
            var employeeIds = responses.Where(r => r.RespondingEmployeeId is not null).Select(r => r.RespondingEmployeeId!.Value).Distinct().ToList();

            var employeeNames = await dbContext.Employees.AsNoTracking()
                .Where(e => employeeIds.Contains(e.Id))
                .ToDictionaryAsync(e => e.Id, e => e.Name.FirstName + " " + e.Name.LastName, cancellationToken);

            individualResponses = responses
                .Select(r => new SurveyIndividualResponseDto(
                    r.Id,
                    r.RespondingEmployeeId,
                    r.RespondingEmployeeId is not null ? employeeNames.GetValueOrDefault(r.RespondingEmployeeId.Value) : null,
                    r.SubmittedAt,
                    answers.Where(a => a.SurveyResponseId == r.Id)
                        .Join(questions, a => a.SurveyQuestionId, q => q.Id, (a, q) => new SurveyIndividualAnswerDto(q.Id, q.Text, a.AnswerText, a.AnswerRating))
                        .ToList()))
                .ToList();
        }

        var dto = new SurveyResultsDto(survey.Id, survey.Title, survey.IsAnonymous, responses.Count, questionResults, individualResponses);

        return Result.Success(dto);
    }
}
