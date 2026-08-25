using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Calibration.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Calibration.Queries.ListCalibrationAdjustments;

public sealed class ListCalibrationAdjustmentsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListCalibrationAdjustmentsQuery, Result<List<CalibrationAdjustmentDto>>>
{
    public async Task<Result<List<CalibrationAdjustmentDto>>> Handle(ListCalibrationAdjustmentsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.CalibrationAdjustments.AsNoTracking();

        if (request.SessionId is not null)
            query = query.Where(a => a.SessionId == request.SessionId);

        if (request.PerformanceReviewId is not null)
            query = query.Where(a => a.PerformanceReviewId == request.PerformanceReviewId);

        var items = await (
            from a in query
            join e in dbContext.Employees.AsNoTracking() on a.AdjustedById equals e.Id
            orderby a.AdjustedAt descending
            select new CalibrationAdjustmentDto(
                a.Id, a.SessionId, a.PerformanceReviewId, a.OriginalScore, a.AdjustedScore, a.Reason,
                a.AdjustedById, e.Name.FirstName + " " + e.Name.LastName, a.AdjustedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
