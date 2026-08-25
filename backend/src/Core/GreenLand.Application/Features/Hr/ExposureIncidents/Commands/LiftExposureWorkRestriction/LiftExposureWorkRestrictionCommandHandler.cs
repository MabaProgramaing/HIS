using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Commands.LiftExposureWorkRestriction;

public sealed class LiftExposureWorkRestrictionCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<LiftExposureWorkRestrictionCommand, Result>
{
    public async Task<Result> Handle(LiftExposureWorkRestrictionCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ExposureIncident>();
        var incident = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (incident is null)
            return Result.Failure(Error.NotFound("ExposureIncident.NotFound", $"Exposure incident '{request.Id}' was not found."));

        if (!incident.WorkRestrictionApplied)
            return Result.Failure(Error.Conflict("ExposureIncident.NoWorkRestriction", "No work restriction is currently applied to this incident."));

        incident.LiftWorkRestriction();
        repository.Update(incident);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
