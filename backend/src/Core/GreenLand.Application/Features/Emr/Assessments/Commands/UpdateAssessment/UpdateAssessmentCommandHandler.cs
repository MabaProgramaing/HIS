using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.Assessments.Commands.UpdateAssessment;

public sealed class UpdateAssessmentCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdateAssessmentCommand, Result>
{
    public async Task<Result> Handle(UpdateAssessmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<Assessment>();
        var assessment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (assessment is null)
            return Result.Failure(Error.NotFound("Assessment.NotFound", $"Assessment '{request.Id}' was not found."));

        try
        {
            assessment.UpdateFindings(request.Score, request.Interpretation, request.Findings, request.Notes);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Assessment.InvalidFindings", ex.Message));
        }

        repository.Update(assessment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
