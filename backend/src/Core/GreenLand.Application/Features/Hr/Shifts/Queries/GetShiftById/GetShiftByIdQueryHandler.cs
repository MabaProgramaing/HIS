using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Shifts.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Shifts.Queries.GetShiftById;

public sealed class GetShiftByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetShiftByIdQuery, Result<ShiftDto>>
{
    public async Task<Result<ShiftDto>> Handle(GetShiftByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from s in dbContext.Shifts.AsNoTracking()
            where s.Id == request.Id
            join f in dbContext.Facilities.AsNoTracking() on s.FacilityId equals f.Id
            select new ShiftDto(
                s.Id, s.FacilityId, f.Name, s.Code, s.Name, s.Type.ToString(),
                s.StartTime, s.EndTime, s.CrossesMidnight, s.BreakMinutes, s.GracePeriodMinutes,
                s.MinimumHours, s.MaximumHours, s.NightWindowStart, s.NightWindowEnd,
                s.WeekendDay1 == null ? null : s.WeekendDay1.ToString(),
                s.WeekendDay2 == null ? null : s.WeekendDay2.ToString(),
                s.IsActive))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<ShiftDto>(Error.NotFound("Shift.NotFound", $"Shift '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
