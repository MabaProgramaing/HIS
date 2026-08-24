using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.SuccessionPlanning.Commands.UpdateSuccessionCandidateAssessment;

public sealed class UpdateSuccessionCandidateAssessmentCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateSuccessionCandidateAssessmentCommand, Result>
{
    public async Task<Result> Handle(UpdateSuccessionCandidateAssessmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SuccessionCandidate>();
        var candidate = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (candidate is null)
            return Result.Failure(Error.NotFound("SuccessionCandidate.NotFound", $"Succession candidate '{request.Id}' was not found."));

        candidate.UpdateAssessment(request.ReadinessLevel, request.PotentialRating, request.RetentionRisk, request.DevelopmentNeeds);

        repository.Update(candidate);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
