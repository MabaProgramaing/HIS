using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.Commands.SetScenarioActive;

public sealed class SetWorkforcePlanningScenarioActiveCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SetWorkforcePlanningScenarioActiveCommand, Result>
{
    public async Task<Result> Handle(SetWorkforcePlanningScenarioActiveCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<WorkforcePlanningScenario>();

        var scenario = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (scenario is null)
            return Result.Failure(Error.NotFound("WorkforcePlanningScenario.NotFound", $"Scenario '{request.Id}' was not found."));

        if (request.IsActive)
            scenario.Activate();
        else
            scenario.Deactivate();

        repository.Update(scenario);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
