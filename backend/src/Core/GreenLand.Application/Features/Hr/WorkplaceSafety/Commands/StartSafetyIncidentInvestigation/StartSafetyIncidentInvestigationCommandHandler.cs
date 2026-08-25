using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Commands.StartSafetyIncidentInvestigation;

public sealed class StartSafetyIncidentInvestigationCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<StartSafetyIncidentInvestigationCommand, Result>
{
    public async Task<Result> Handle(StartSafetyIncidentInvestigationCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<SafetyIncident>();
        var incident = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (incident is null)
            return Result.Failure(Error.NotFound("SafetyIncident.NotFound", $"Safety incident '{request.Id}' was not found."));

        if (incident.Status != SafetyIncidentStatus.Reported)
            return Result.Failure(Error.Conflict("SafetyIncident.NotReported", "Only a reported incident can move into investigation."));

        incident.StartInvestigation(request.InvestigatorId);
        repository.Update(incident);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
