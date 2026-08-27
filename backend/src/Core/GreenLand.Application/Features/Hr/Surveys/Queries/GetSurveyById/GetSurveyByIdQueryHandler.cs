using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Surveys.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Surveys.Queries.GetSurveyById;

public sealed class GetSurveyByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetSurveyByIdQuery, Result<SurveyDetailDto>>
{
    public async Task<Result<SurveyDetailDto>> Handle(GetSurveyByIdQuery request, CancellationToken cancellationToken)
    {
        var survey = await dbContext.Surveys.AsNoTracking()
            .Where(s => s.Id == request.Id)
            .Select(s => new SurveyDto(s.Id, s.Title, s.SurveyType.ToString(), s.IsAnonymous, s.Status.ToString(), s.OpensAt, s.ClosesAt, s.CreatedAt))
            .FirstOrDefaultAsync(cancellationToken);

        if (survey is null)
            return Result.Failure<SurveyDetailDto>(Error.NotFound("Survey.NotFound", $"Survey '{request.Id}' was not found."));

        var questions = await dbContext.SurveyQuestions.AsNoTracking()
            .Where(q => q.SurveyId == request.Id)
            .OrderBy(q => q.DisplayOrder)
            .Select(q => new SurveyQuestionDto(q.Id, q.SurveyId, q.Text, q.QuestionType.ToString(), q.DisplayOrder))
            .ToListAsync(cancellationToken);

        return Result.Success(new SurveyDetailDto(survey, questions));
    }
}
