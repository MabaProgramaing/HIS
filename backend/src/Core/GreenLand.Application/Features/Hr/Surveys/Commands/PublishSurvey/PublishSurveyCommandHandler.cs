using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Surveys.Commands.PublishSurvey;

public sealed class PublishSurveyCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<PublishSurveyCommand, Result>
{
    public async Task<Result> Handle(PublishSurveyCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Survey>();
        var survey = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (survey is null)
            return Result.Failure(Error.NotFound("Survey.NotFound", $"Survey '{request.Id}' was not found."));

        if (survey.Status != SurveyStatus.Draft)
            return Result.Failure(Error.Conflict("Survey.NotDraft", "Only a draft survey can be published."));

        var hasQuestions = await dbContext.SurveyQuestions.AsNoTracking().AnyAsync(q => q.SurveyId == request.Id, cancellationToken);

        if (!hasQuestions)
            return Result.Failure(Error.Conflict("Survey.NoQuestions", "A survey needs at least one question before it can be published."));

        survey.Publish();
        repository.Update(survey);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
