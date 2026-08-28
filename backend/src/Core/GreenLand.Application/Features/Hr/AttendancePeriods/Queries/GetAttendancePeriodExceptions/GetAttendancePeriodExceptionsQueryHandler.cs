using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AttendancePeriods.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.AttendancePeriods.Queries.GetAttendancePeriodExceptions;

public sealed class GetAttendancePeriodExceptionsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetAttendancePeriodExceptionsQuery, Result<IReadOnlyList<AttendancePeriodExceptionDto>>>
{
    public async Task<Result<IReadOnlyList<AttendancePeriodExceptionDto>>> Handle(GetAttendancePeriodExceptionsQuery request, CancellationToken cancellationToken)
    {
        var period = await dbContext.AttendancePeriods.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (period is null)
            return Result.Failure<IReadOnlyList<AttendancePeriodExceptionDto>>(Error.NotFound("AttendancePeriod.NotFound", $"Attendance period '{request.Id}' was not found."));

        var items = await (
            from ar in AttendancePeriodExceptionQuery.Build(dbContext, period)
            join e in dbContext.Employees.AsNoTracking() on ar.EmployeeId equals e.Id
            orderby ar.AttendanceDate, e.EmployeeNumber
            select new AttendancePeriodExceptionDto(
                e.Id, e.EmployeeNumber, e.Name.FirstName + " " + e.Name.LastName, ar.AttendanceDate, ar.HasMissingPunch, ar.IsAbsent))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<AttendancePeriodExceptionDto>>(items);
    }
}
