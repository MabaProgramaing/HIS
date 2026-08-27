using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Attendance.DTOs;
using GreenLand.Application.Features.Hr.Attendance.Queries.ListAttendanceRecords;
using MediatR;

namespace GreenLand.Application.Features.Hr.Ess.Attendance;

public sealed record EssListMyAttendanceQuery(DateOnly DateFrom, DateOnly DateTo, bool ExceptionsOnly)
    : IQuery<Result<List<AttendanceRecordDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:ess:access";
}

public sealed class EssListMyAttendanceQueryHandler(ICurrentEmployeeResolver employeeResolver, IApplicationDbContext dbContext)
    : IRequestHandler<EssListMyAttendanceQuery, Result<List<AttendanceRecordDto>>>
{
    public async Task<Result<List<AttendanceRecordDto>>> Handle(EssListMyAttendanceQuery request, CancellationToken cancellationToken)
    {
        var employeeResult = await employeeResolver.ResolveCurrentEmployeeAsync(cancellationToken);

        if (employeeResult.IsFailure)
            return Result.Failure<List<AttendanceRecordDto>>(employeeResult.FirstError);

        var query = new ListAttendanceRecordsQuery(employeeResult.Value.Id, request.DateFrom, request.DateTo, request.ExceptionsOnly);

        return await new ListAttendanceRecordsQueryHandler(dbContext).Handle(query, cancellationToken);
    }
}
