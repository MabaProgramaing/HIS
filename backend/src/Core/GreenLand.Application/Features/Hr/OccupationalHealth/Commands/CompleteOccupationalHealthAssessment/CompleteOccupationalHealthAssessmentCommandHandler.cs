using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Commands.CompleteOccupationalHealthAssessment;

public sealed class CompleteOccupationalHealthAssessmentCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CompleteOccupationalHealthAssessmentCommand, Result>
{
    public async Task<Result> Handle(CompleteOccupationalHealthAssessmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OccupationalHealthAssessment>();

        var assessment = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (assessment is null)
            return Result.Failure(Error.NotFound("OccupationalHealthAssessment.NotFound", $"Assessment '{request.Id}' was not found."));

        if (assessment.Status != OccupationalHealthAssessmentStatus.Scheduled)
            return Result.Failure(Error.Conflict("OccupationalHealthAssessment.NotScheduled", "Only a scheduled assessment can be completed."));

        if (request.FitnessStatus == FitnessForWorkStatus.Restricted && string.IsNullOrWhiteSpace(request.RestrictionDetails))
            return Result.Failure(Error.Validation("OccupationalHealthAssessment.RestrictionDetailsRequired", "Restriction details are required when the outcome is Restricted."));

        if (request.RestrictionEndDate is not null && request.RestrictionStartDate is not null && request.RestrictionEndDate < request.RestrictionStartDate)
            return Result.Failure(Error.Validation("OccupationalHealthAssessment.InvalidRestrictionDateRange", "Restriction end date cannot be before the start date."));

        assessment.Complete(
            request.FitnessStatus, request.ConductedBy, request.RestrictionDetails,
            request.RestrictionStartDate, request.RestrictionEndDate, request.NextAssessmentDueDate, dateTimeProvider.UtcNow);

        repository.Update(assessment);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
