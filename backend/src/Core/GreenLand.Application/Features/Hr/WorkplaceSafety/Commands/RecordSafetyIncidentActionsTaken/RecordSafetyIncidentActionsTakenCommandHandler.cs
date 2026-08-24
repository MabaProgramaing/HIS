using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.RecordSafetyIncidentActionsTaken;

public sealed class RecordSafetyIncidentActionsTakenCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RecordSafetyIncidentActionsTakenCommand, Result>
{
    public async Task<Result> Handle(RecordSafetyIncidentActionsTakenCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SafetyIncident>();
        var incident = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (incident is null)
            return Result.Failure(Error.NotFound("SafetyIncident.NotFound", $"Safety incident '{request.Id}' was not found."));

        if (incident.Status != SafetyIncidentStatus.UnderInvestigation)
            return Result.Failure(Error.Conflict("SafetyIncident.NotUnderInvestigation", "Only an incident under investigation can have its actions recorded."));

        incident.RecordActionsTaken(request.RootCause, request.CorrectiveActions, request.PreventiveActions, dateTimeProvider.UtcNow);
        repository.Update(incident);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
