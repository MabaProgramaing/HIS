using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkCalendars.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.WorkCalendars.Queries.ListWorkCalendars;

public sealed class ListWorkCalendarsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListWorkCalendarsQuery, Result<IReadOnlyList<WorkCalendarDto>>>
{
    public async Task<Result<IReadOnlyList<WorkCalendarDto>>> Handle(ListWorkCalendarsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.WorkCalendars.AsNoTracking();

        if (request.FacilityId is not null)
            query = query.Where(c => c.FacilityId == request.FacilityId);

        if (!request.IncludeInactive)
            query = query.Where(c => c.IsActive);

        var joined =
            from c in query
            join f in dbContext.Facilities.AsNoTracking() on c.FacilityId equals f.Id into facilities
            from f in facilities.DefaultIfEmpty()
            orderby c.FacilityId, c.EffectiveFrom descending
            select new WorkCalendarDto(
                c.Id, c.FacilityId, f == null ? null : f.Name,
                c.WeekendDay1.ToString(), c.WeekendDay2 == null ? null : c.WeekendDay2.ToString(),
                c.EffectiveFrom, c.IsActive, c.CreatedAt);

        var calendars = await joined.ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<WorkCalendarDto>>(calendars);
    }
}
