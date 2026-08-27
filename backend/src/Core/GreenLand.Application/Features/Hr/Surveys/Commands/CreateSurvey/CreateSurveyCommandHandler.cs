using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Surveys.Commands.CreateSurvey;

public sealed class CreateSurveyCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CreateSurveyCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateSurveyCommand request, CancellationToken cancellationToken)
    {
        var survey = Survey.Create(request.Title, request.SurveyType, request.IsAnonymous, request.OpensAt, request.ClosesAt);
        await unitOfWork.Repository<Survey>().AddAsync(survey, cancellationToken);

        var questionRepository = unitOfWork.Repository<SurveyQuestion>();

        foreach (var input in request.Questions)
        {
            var question = SurveyQuestion.Create(survey.Id, input.Text, input.QuestionType, input.DisplayOrder);
            await questionRepository.AddAsync(question, cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(survey.Id);
    }
}
