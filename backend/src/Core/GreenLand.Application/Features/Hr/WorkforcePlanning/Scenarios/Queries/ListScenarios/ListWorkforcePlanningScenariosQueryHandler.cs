using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkforcePlanning.Scenarios.Queries.ListScenarios;

public sealed class ListWorkforcePlanningScenariosQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWorkforcePlanningScenariosQuery, Result<IReadOnlyList<WorkforcePlanningScenarioDto>>>
{
    public async Task<Result<IReadOnlyList<WorkforcePlanningScenarioDto>>> Handle(
        ListWorkforcePlanningScenariosQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.WorkforcePlanningScenarios.AsNoTracking();

        if (!request.IncludeInactive)
            query = query.Where(s => s.IsActive);

        var joined =
            from s in query
            join f in dbContext.Facilities.AsNoTracking() on s.FacilityId equals f.Id into facilities
            from f in facilities.DefaultIfEmpty()
            join u in dbContext.OrgUnits.AsNoTracking() on s.OrgUnitId equals u.Id into orgUnits
            from u in orgUnits.DefaultIfEmpty()
            orderby s.CreatedAt descending
            select new WorkforcePlanningScenarioDto(
                s.Id, s.Name, s.FacilityId, f == null ? null : f.Name, s.OrgUnitId, u == null ? null : u.Name,
                s.PeriodStart, s.PeriodEnd, s.AssumedAnnualAttritionRatePercent, s.PlannedNetHeadcountChange,
                s.AssumedAverageAnnualSalary, s.Notes, s.IsActive, s.CreatedAt);

        var scenarios = await joined.ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<WorkforcePlanningScenarioDto>>(scenarios);
    }
}
