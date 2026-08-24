using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Attendance.DTOs;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Attendance.Queries.ListAttendanceRecords;

public sealed class ListAttendanceRecordsQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<ListAttendanceRecordsQuery, Result<List<AttendanceRecordDto>>>
{
    public async Task<Result<List<AttendanceRecordDto>>> Handle(ListAttendanceRecordsQuery request, CancellationToken cancellationToken)
    {
        var query = dbContext.AttendanceRecords.AsNoTracking()
            .Where(r => r.AttendanceDate >= request.DateFrom && r.AttendanceDate <= request.DateTo);

        if (request.EmployeeId is not null)
            query = query.Where(r => r.EmployeeId == request.EmployeeId);

        if (request.ExceptionsOnly)
            query = query.Where(r => r.HasMissingPunch || r.IsAbsent || r.LateMinutes > 0 || r.EarlyLeaveMinutes > 0 || r.OvertimeMinutes > 0);

        var items = await (
            from r in query
            join e in dbContext.Employees.AsNoTracking() on r.EmployeeId equals e.Id
            join s in dbContext.Shifts.AsNoTracking() on r.ShiftId equals s.Id into shifts
            from s in shifts.DefaultIfEmpty()
            orderby r.AttendanceDate descending, e.Name.FirstName
            select new AttendanceRecordDto(
                r.Id, r.EmployeeId, e.Name.FirstName + " " + e.Name.LastName, r.AttendanceDate, r.ShiftId, s != null ? s.Name : null,
                r.CheckInAt, r.CheckOutAt, r.WorkingMinutes, r.RequiredMinutes, r.LateMinutes, r.EarlyLeaveMinutes, r.OvertimeMinutes,
                r.NightMinutes, r.WeekendMinutes, r.HolidayMinutes, r.BreakMinutes, r.HasMissingPunch, r.IsAbsent, r.IsHoliday, r.IsWeekend,
                r.IsOnApprovedLeave, r.LastCalculatedAt))
            .ToListAsync(cancellationToken);

        return Result.Success(items);
    }
}
