using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Surveys.Commands.SubmitSurveyResponse;

/// <summary>
/// The one place spec §199's "allow anonymity where appropriate" is actually enforced: a
/// <see cref="Survey.IsAnonymous"/> survey can never end up with a <see cref="SurveyResponse.RespondingEmployeeId"/> --
/// this is a guard-then-fail check, not a nullable column nobody checks. A caller (bypassing the ESS
/// wrapper) that tries to attach an employee id to an anonymous survey's response is rejected outright,
/// rather than having the id silently stripped, so the guard is provably real rather than cosmetic.
/// </summary>
public sealed class SubmitSurveyResponseCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<SubmitSurveyResponseCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(SubmitSurveyResponseCommand request, CancellationToken cancellationToken)
    {
        var survey = await unitOfWork.Repository<Survey>().GetByIdAsync(request.SurveyId, cancellationToken);

        if (survey is null)
            return Result.Failure<Guid>(Error.NotFound("Survey.NotFound", $"Survey '{request.SurveyId}' was not found."));

        if (survey.Status != SurveyStatus.Active)
            return Result.Failure<Guid>(Error.Conflict("Survey.NotActive", "This survey is not currently accepting responses."));

        if (survey.IsAnonymous && request.RespondingEmployeeId is not null)
            return Result.Failure<Guid>(Error.Validation(
                "SurveyResponse.AnonymityViolation", "An anonymous survey cannot record a responding employee."));

        var questions = await dbContext.SurveyQuestions.AsNoTracking()
            .Where(q => q.SurveyId == request.SurveyId)
            .ToDictionaryAsync(q => q.Id, cancellationToken);

        foreach (var answer in request.Answers)
        {
            if (!questions.TryGetValue(answer.SurveyQuestionId, out var question))
                return Result.Failure<Guid>(Error.Validation(
                    "SurveyResponse.InvalidQuestion", $"Question '{answer.SurveyQuestionId}' does not belong to this survey."));

            var shapeError = question.QuestionType switch
            {
                SurveyQuestionType.Rating1To5 when answer.AnswerRating is null or < 1 or > 5 =>
                    "A Rating1To5 question requires an answer rating between 1 and 5.",
                SurveyQuestionType.FreeText when string.IsNullOrWhiteSpace(answer.AnswerText) =>
                    "A FreeText question requires non-empty answer text.",
                SurveyQuestionType.YesNo when !string.Equals(answer.AnswerText, "Yes", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(answer.AnswerText, "No", StringComparison.OrdinalIgnoreCase) =>
                    "A YesNo question requires answer text of exactly 'Yes' or 'No'.",
                _ => null
            };

            if (shapeError is not null)
                return Result.Failure<Guid>(Error.Validation("SurveyResponse.InvalidAnswer", shapeError));
        }

        var response = SurveyResponse.Create(request.SurveyId, request.RespondingEmployeeId, dateTimeProvider.UtcNow);
        await unitOfWork.Repository<SurveyResponse>().AddAsync(response, cancellationToken);

        var answerRepository = unitOfWork.Repository<SurveyAnswer>();

        foreach (var answer in request.Answers)
        {
            var question = questions[answer.SurveyQuestionId];

            var normalizedText = question.QuestionType == SurveyQuestionType.YesNo
                ? (string.Equals(answer.AnswerText, "Yes", StringComparison.OrdinalIgnoreCase) ? "Yes" : "No")
                : answer.AnswerText;

            var surveyAnswer = SurveyAnswer.Create(response.Id, answer.SurveyQuestionId, normalizedText, answer.AnswerRating);
            await answerRepository.AddAsync(surveyAnswer, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(response.Id);
    }
}
