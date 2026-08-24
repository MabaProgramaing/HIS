using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.ClearExposureForDuty;

public sealed class ClearExposureForDutyCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ClearExposureForDutyCommand, Result>
{
    public async Task<Result> Handle(ClearExposureForDutyCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ExposureIncident>();
        var incident = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (incident is null)
            return Result.Failure(Error.NotFound("ExposureIncident.NotFound", $"Exposure incident '{request.Id}' was not found."));

        if (incident.Status != ExposureIncidentStatus.UnderManagement)
            return Result.Failure(Error.Conflict("ExposureIncident.NotUnderManagement", "Only an incident under management can be cleared."));

        incident.ClearForDuty(request.ClearedBy, dateTimeProvider.UtcNow);
        repository.Update(incident);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
