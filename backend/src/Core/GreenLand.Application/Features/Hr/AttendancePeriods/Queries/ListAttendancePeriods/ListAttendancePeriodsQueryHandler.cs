using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AttendancePeriods.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.AttendancePeriods.Queries.ListAttendancePeriods;

public sealed class ListAttendancePeriodsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAttendancePeriodsQuery, Result<IReadOnlyList<AttendancePeriodDto>>>
{
    public async Task<Result<IReadOnlyList<AttendancePeriodDto>>> Handle(ListAttendancePeriodsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.AttendancePeriods.AsNoTracking();

        if (request.FacilityId is not null)
            query = query.Where(p => p.FacilityId == request.FacilityId);

        if (request.Status is not null)
            query = query.Where(p => p.Status == request.Status);

        var items = await (
            from p in query
            join f in dbContext.Facilities.AsNoTracking() on p.FacilityId equals f.Id
            orderby p.PeriodStart descending
            select new AttendancePeriodDto(p.Id, p.FacilityId, f.Name, p.PeriodStart, p.PeriodEnd, p.Status.ToString(), p.ReviewStartedAt, p.ClosedAt, p.ExportedAt))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<AttendancePeriodDto>>(items);
    }
}
