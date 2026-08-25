using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Calibration.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Calibration.Queries.GetCalibrationSessionById;

public sealed class GetCalibrationSessionByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetCalibrationSessionByIdQuery, Result<CalibrationSessionDto>>
{
    public async Task<Result<CalibrationSessionDto>> Handle(GetCalibrationSessionByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from s in dbContext.CalibrationSessions.AsNoTracking()
            where s.Id == request.Id
            join c in dbContext.PerformanceReviewCycles.AsNoTracking() on s.CycleId equals c.Id
            join e in dbContext.Employees.AsNoTracking() on s.CalibratorId equals e.Id
            select new CalibrationSessionDto(
                s.Id, s.CycleId, c.Name, s.Name, s.OrgUnitId, s.FacilityId, s.CalibratorId,
                e.Name.FirstName + " " + e.Name.LastName, s.Status.ToString(), s.OpenedAt, s.ClosedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<CalibrationSessionDto>(Error.NotFound("CalibrationSession.NotFound", $"Calibration session '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
