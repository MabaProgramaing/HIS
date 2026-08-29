using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AttendancePeriods.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.AttendancePeriods.Queries.GetAttendancePeriodById;

public sealed class GetAttendancePeriodByIdQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetAttendancePeriodByIdQuery, Result<AttendancePeriodDto>>
{
    public async Task<Result<AttendancePeriodDto>> Handle(GetAttendancePeriodByIdQuery request, CancellationToken cancellationToken)
    {
        var dto = await (
            from p in dbContext.AttendancePeriods.AsNoTracking()
            join f in dbContext.Facilities.AsNoTracking() on p.FacilityId equals f.Id
            where p.Id == request.Id
            select new AttendancePeriodDto(p.Id, p.FacilityId, f.Name, p.PeriodStart, p.PeriodEnd, p.Status.ToString(), p.ReviewStartedAt, p.ClosedAt, p.ExportedAt))
            .FirstOrDefaultAsync(cancellationToken);

        return dto is null
            ? Result.Failure<AttendancePeriodDto>(Error.NotFound("AttendancePeriod.NotFound", $"Attendance period '{request.Id}' was not found."))
            : Result.Success(dto);
    }
}
