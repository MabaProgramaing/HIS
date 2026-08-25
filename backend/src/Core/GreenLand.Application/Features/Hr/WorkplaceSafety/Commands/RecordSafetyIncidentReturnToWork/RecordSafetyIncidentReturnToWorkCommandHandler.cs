using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.RecordSafetyIncidentReturnToWork;

public sealed class RecordSafetyIncidentReturnToWorkCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RecordSafetyIncidentReturnToWorkCommand, Result>
{
    public async Task<Result> Handle(RecordSafetyIncidentReturnToWorkCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SafetyIncident>();
        var incident = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (incident is null)
            return Result.Failure(Error.NotFound("SafetyIncident.NotFound", $"Safety incident '{request.Id}' was not found."));

        if (incident.InjuredEmployeeId is null)
            return Result.Failure(Error.Conflict("SafetyIncident.NoInjuredEmployee", "Only an incident with an injured employee can record a return-to-work date."));

        if (incident.Status == SafetyIncidentStatus.Closed)
            return Result.Failure(Error.Conflict("SafetyIncident.AlreadyClosed", "Cannot record a return-to-work date on a closed incident."));

        incident.RecordReturnToWork(request.ReturnToWorkDate);
        repository.Update(incident);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
