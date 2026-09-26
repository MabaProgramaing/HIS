using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Calibration.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Calibration.Queries.ListCalibrationSessions;

public sealed class ListCalibrationSessionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCalibrationSessionsQuery, Result<PagedResult<CalibrationSessionDto>>>
{
    public async Task<Result<PagedResult<CalibrationSessionDto>>> Handle(ListCalibrationSessionsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CalibrationSessions.AsNoTracking();

        if (request.CycleId is not null)
            query = query.Where(s => s.CycleId == request.CycleId);

        if (request.Status is not null)
            query = query.Where(s => s.Status == request.Status);

        var joined =
            from s in query
            join c in dbContext.PerformanceReviewCycles.AsNoTracking() on s.CycleId equals c.Id
            join e in dbContext.Employees.AsNoTracking() on s.CalibratorId equals e.Id
            orderby s.OpenedAt descending, s.Id
            select new { s, c, e };

        var totalCount = await joined.CountAsync(cancellationToken);

        var items = await joined
            .Skip((request.PageNumber - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(x => new CalibrationSessionDto(
                x.s.Id, x.s.CycleId, x.c.Name, x.s.Name, x.s.OrgUnitId, x.s.FacilityId, x.s.CalibratorId,
                x.e.Name.FirstName + " " + x.e.Name.LastName, x.s.Status.ToString(), x.s.OpenedAt, x.s.ClosedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(new PagedResult<CalibrationSessionDto>(items, totalCount, request.PageNumber, request.PageSize));
    }
}
