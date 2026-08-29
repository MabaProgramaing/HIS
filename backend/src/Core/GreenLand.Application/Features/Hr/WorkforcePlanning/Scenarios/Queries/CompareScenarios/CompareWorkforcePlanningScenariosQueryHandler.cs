using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios;
using GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.Queries.CompareScenarios;

public sealed class CompareWorkforcePlanningScenariosQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CompareWorkforcePlanningScenariosQuery, Result<IReadOnlyList<WorkforcePlanningScenarioComparisonDto>>>
{
    public async Task<Result<IReadOnlyList<WorkforcePlanningScenarioComparisonDto>>> Handle(
        CompareWorkforcePlanningScenariosQuery request, CancellationToken cancellationToken)
    {
        if (request.ScenarioIds.Count == 0)
            return Result.Failure<IReadOnlyList<WorkforcePlanningScenarioComparisonDto>>(
                Error.Validation("WorkforcePlanningScenario.NoScenariosSelected", "At least one scenario must be selected to compare."));

        var scenarios = await dbContext.WorkforcePlanningScenarios.AsNoTracking()
            .Where(s => request.ScenarioIds.Contains(s.Id))
            .ToListAsync(cancellationToken);

        var missingId = request.ScenarioIds.FirstOrDefault(id => scenarios.All(s => s.Id != id));

        if (missingId != Guid.Empty)
            return Result.Failure<IReadOnlyList<WorkforcePlanningScenarioComparisonDto>>(
                Error.NotFound("WorkforcePlanningScenario.NotFound", $"Scenario '{missingId}' was not found."));

        var scenariosById = scenarios.ToDictionary(s => s.Id);
        var comparisons = new List<WorkforcePlanningScenarioComparisonDto>();

        foreach (var id in request.ScenarioIds)
        {
            var comparison = await WorkforcePlanningScenarioProjector.ProjectAsync(dbContext, dateTimeProvider, scenariosById[id], cancellationToken);
            comparisons.Add(comparison);
        }

        return Result.Success<IReadOnlyList<WorkforcePlanningScenarioComparisonDto>>(comparisons);
    }
}
