using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.Commands.CreateScenario;

public sealed class CreateWorkforcePlanningScenarioCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CreateWorkforcePlanningScenarioCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateWorkforcePlanningScenarioCommand request, CancellationToken cancellationToken)
    {
        if (request.FacilityId is not null && !await dbContext.Facilities.AsNoTracking().AnyAsync(f => f.Id == request.FacilityId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("WorkforcePlanningScenario.InvalidFacility", "The specified facility does not exist."));

        if (request.OrgUnitId is not null && !await dbContext.OrgUnits.AsNoTracking().AnyAsync(u => u.Id == request.OrgUnitId, cancellationToken))
            return Result.Failure<Guid>(Error.Validation("WorkforcePlanningScenario.InvalidOrgUnit", "The specified org unit does not exist."));

        var scenario = WorkforcePlanningScenario.Create(
            request.Name, request.FacilityId, request.OrgUnitId, request.PeriodStart, request.PeriodEnd,
            request.AssumedAnnualAttritionRatePercent, request.PlannedNetHeadcountChange, request.AssumedAverageAnnualSalary, request.Notes);

        await unitOfWork.Repository<WorkforcePlanningScenario>().AddAsync(scenario, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(scenario.Id);
    }
}
