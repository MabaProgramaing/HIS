using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.CloseSafetyIncident;

public sealed class CloseSafetyIncidentCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CloseSafetyIncidentCommand, Result>
{
    public async Task<Result> Handle(CloseSafetyIncidentCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SafetyIncident>();
        var incident = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (incident is null)
            return Result.Failure(Error.NotFound("SafetyIncident.NotFound", $"Safety incident '{request.Id}' was not found."));

        if (incident.Status != SafetyIncidentStatus.ActionTaken)
            return Result.Failure(Error.Conflict("SafetyIncident.NotActionTaken", "Only an incident with recorded corrective actions can be closed."));

        incident.Close(request.ClosureNotes, dateTimeProvider.UtcNow);
        repository.Update(incident);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
