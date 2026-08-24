using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Shifts.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Shifts.Queries.ListShifts;

public sealed class ListShiftsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListShiftsQuery, Result<IReadOnlyList<ShiftDto>>>
{
    public async Task<Result<IReadOnlyList<ShiftDto>>> Handle(ListShiftsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.Shifts.AsNoTracking();

        if (request.FacilityId is not null)
            query = query.Where(s => s.FacilityId == request.FacilityId);

        if (!request.IncludeInactive)
            query = query.Where(s => s.IsActive);

        var shifts = await (
            from s in query
            join f in dbContext.Facilities.AsNoTracking() on s.FacilityId equals f.Id
            orderby s.Code
            select new ShiftDto(
                s.Id, s.FacilityId, f.Name, s.Code, s.Name, s.Type.ToString(),
                s.StartTime, s.EndTime, s.CrossesMidnight, s.BreakMinutes, s.GracePeriodMinutes,
                s.MinimumHours, s.MaximumHours, s.NightWindowStart, s.NightWindowEnd,
                s.WeekendDay1 == null ? null : s.WeekendDay1.ToString(),
                s.WeekendDay2 == null ? null : s.WeekendDay2.ToString(),
                s.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<ShiftDto>>(shifts);
    }
}
