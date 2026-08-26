using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.Surveys.Commands.CloseSurvey;

public sealed class CloseSurveyCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CloseSurveyCommand, Result>
{
    public async Task<Result> Handle(CloseSurveyCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Survey>();
        var survey = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (survey is null)
            return Result.Failure(Error.NotFound("Survey.NotFound", $"Survey '{request.Id}' was not found."));

        if (survey.Status != SurveyStatus.Active)
            return Result.Failure(Error.Conflict("Survey.NotActive", "Only an active survey can be closed."));

        survey.Close();
        repository.Update(survey);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
