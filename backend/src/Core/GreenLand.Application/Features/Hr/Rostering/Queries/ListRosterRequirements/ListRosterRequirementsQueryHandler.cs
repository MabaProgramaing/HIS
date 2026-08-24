using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Rostering.Queries.ListRosterRequirements;

public sealed class ListRosterRequirementsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListRosterRequirementsQuery, Result<IReadOnlyList<RosterRequirementDto>>>
{
    public async Task<Result<IReadOnlyList<RosterRequirementDto>>> Handle(ListRosterRequirementsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.RosterRequirements.AsNoTracking();

        if (request.OrgUnitId is not null)
            query = query.Where(r => r.OrgUnitId == request.OrgUnitId);

        if (!request.IncludeInactive)
            query = query.Where(r => r.IsActive);

        var items = await (
            from r in query
            join u in dbContext.OrgUnits.AsNoTracking() on r.OrgUnitId equals u.Id
            join s in dbContext.Shifts.AsNoTracking() on r.ShiftId equals s.Id
            join j in dbContext.Jobs.AsNoTracking() on r.JobId equals j.Id
            orderby u.Name, s.Code
            select new RosterRequirementDto(
                r.Id, r.OrgUnitId, u.Name, r.ShiftId, s.Name, r.JobId, j.Name,
                r.DayOfWeek == null ? null : r.DayOfWeek.ToString(), r.MinimumCount, r.MinimumJobGradeLevel, r.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<RosterRequirementDto>>(items);
    }
}
