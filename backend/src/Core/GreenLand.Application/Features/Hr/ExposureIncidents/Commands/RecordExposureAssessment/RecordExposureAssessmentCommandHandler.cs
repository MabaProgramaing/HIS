using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.RecordExposureAssessment;

public sealed class RecordExposureAssessmentCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordExposureAssessmentCommand, Result>
{
    public async Task<Result> Handle(RecordExposureAssessmentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ExposureIncident>();
        var incident = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (incident is null)
            return Result.Failure(Error.NotFound("ExposureIncident.NotFound", $"Exposure incident '{request.Id}' was not found."));

        if (incident.Status != ExposureIncidentStatus.Reported)
            return Result.Failure(Error.Conflict("ExposureIncident.NotReported", "Only a reported incident can have its initial assessment recorded."));

        if (request.ProphylaxisGiven && string.IsNullOrWhiteSpace(request.ProphylaxisDetails))
            return Result.Failure(Error.Validation("ExposureIncident.ProphylaxisDetailsRequired", "Prophylaxis details are required when prophylaxis was given."));

        incident.RecordAssessment(request.AssessmentNotes, request.ProphylaxisGiven, request.ProphylaxisDetails, dateTimeProvider.UtcNow);
        repository.Update(incident);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
