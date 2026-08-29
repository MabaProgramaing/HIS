using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.Commands.UpdateScenario;

public sealed class UpdateWorkforcePlanningScenarioCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateWorkforcePlanningScenarioCommand, Result>
{
    public async Task<Result> Handle(UpdateWorkforcePlanningScenarioCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<WorkforcePlanningScenario>();

        var scenario = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (scenario is null)
            return Result.Failure(Error.NotFound("WorkforcePlanningScenario.NotFound", $"Scenario '{request.Id}' was not found."));

        scenario.Update(
            request.Name, request.PeriodStart, request.PeriodEnd, request.AssumedAnnualAttritionRatePercent,
            request.PlannedNetHeadcountChange, request.AssumedAverageAnnualSalary, request.Notes);

        repository.Update(scenario);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
