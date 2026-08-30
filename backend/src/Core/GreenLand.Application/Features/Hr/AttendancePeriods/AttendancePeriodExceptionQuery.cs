using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.AttendancePeriods;

/// <summary>Spec §13.5's "expose unresolved exceptions before payroll cutoff" -- a missing punch or an
/// unexplained absence, for any employee at this period's facility, not excused by an approved leave.
/// Shared between the exceptions-list query and <c>CloseAttendancePeriodCommandHandler</c>'s own summary
/// count, so both always agree on exactly what counts as "unresolved."</summary>
public static class AttendancePeriodExceptionQuery
{
    public static IQueryable<AttendanceRecord> Build(IApplicationDbContext dbContext, AttendancePeriod period) =>
        from ar in dbContext.AttendanceRecords.AsNoTracking()
        join e in dbContext.Employees.AsNoTracking() on ar.EmployeeId equals e.Id
        join p in dbContext.Positions.AsNoTracking() on e.CurrentPositionId equals p.Id
        where p.FacilityId == period.FacilityId
              && ar.AttendanceDate >= period.PeriodStart && ar.AttendanceDate <= period.PeriodEnd
              && !ar.IsOnApprovedLeave && (ar.HasMissingPunch || ar.IsAbsent)
        select ar;
}
