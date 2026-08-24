using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.PublicHolidays.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PublicHolidays.Queries.ListPublicHolidays;

public sealed class ListPublicHolidaysQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListPublicHolidaysQuery, Result<IReadOnlyList<PublicHolidayDto>>>
{
    public async Task<Result<IReadOnlyList<PublicHolidayDto>>> Handle(ListPublicHolidaysQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.PublicHolidays.AsNoTracking();

        if (request.FacilityId is not null)
            query = query.Where(h => h.FacilityId == null || h.FacilityId == request.FacilityId);

        if (request.DateFrom is not null)
            query = query.Where(h => h.HolidayDate >= request.DateFrom);

        if (request.DateTo is not null)
            query = query.Where(h => h.HolidayDate <= request.DateTo);

        if (!request.IncludeInactive)
            query = query.Where(h => h.IsActive);

        var holidays = await (
            from h in query
            join f in dbContext.Facilities.AsNoTracking() on h.FacilityId equals f.Id into facilities
            from f in facilities.DefaultIfEmpty()
            orderby h.HolidayDate
            select new PublicHolidayDto(
                h.Id, h.FacilityId, f == null ? null : f.Name, h.HolidayDate, h.Name, h.Type.ToString(), h.IsActive))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<PublicHolidayDto>>(holidays);
    }
}
