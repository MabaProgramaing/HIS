using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Attendance.DTOs;

namespace GreenLand.Application.Features.Hr.Attendance.Queries.ListAttendanceRecords;

public sealed record ListAttendanceRecordsQuery(Guid? EmployeeId, DateOnly DateFrom, DateOnly DateTo, bool ExceptionsOnly)
    : IQuery<Result<List<AttendanceRecordDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:attendance:read";
}
