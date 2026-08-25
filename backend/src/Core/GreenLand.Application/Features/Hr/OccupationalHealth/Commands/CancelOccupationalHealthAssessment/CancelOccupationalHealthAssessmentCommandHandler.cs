using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Commands.CancelOccupationalHealthAssessment;

public sealed class CancelOccupationalHealthAssessmentCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CancelOccupationalHealthAssessmentCommand, Result>
{
    public async Task<Result> Handle(CancelOccupationalHealthAssessmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OccupationalHealthAssessment>();

        var assessment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (assessment is null)
            return Result.Failure(Error.NotFound("OccupationalHealthAssessment.NotFound", $"Assessment '{request.Id}' was not found."));

        if (assessment.Status != OccupationalHealthAssessmentStatus.Scheduled)
            return Result.Failure(Error.Conflict("OccupationalHealthAssessment.NotScheduled", "Only a scheduled assessment can be cancelled."));

        assessment.Cancel(request.Reason, dateTimeProvider.UtcNow);

        repository.Update(assessment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
