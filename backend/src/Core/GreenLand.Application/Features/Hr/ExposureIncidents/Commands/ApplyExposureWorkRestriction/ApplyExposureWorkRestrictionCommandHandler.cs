using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.ApplyExposureWorkRestriction;

public sealed class ApplyExposureWorkRestrictionCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ApplyExposureWorkRestrictionCommand, Result>
{
    public async Task<Result> Handle(ApplyExposureWorkRestrictionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ExposureIncident>();
        var incident = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (incident is null)
            return Result.Failure(Error.NotFound("ExposureIncident.NotFound", $"Exposure incident '{request.Id}' was not found."));

        if (incident.Status != ExposureIncidentStatus.UnderManagement)
            return Result.Failure(Error.Conflict("ExposureIncident.NotUnderManagement", "Only an incident under management can have a work restriction applied."));

        incident.ApplyWorkRestriction(request.Details, request.StartDate, request.EndDate);
        repository.Update(incident);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
