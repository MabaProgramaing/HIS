using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Attendance;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.RawAttendance.Queries.GetAttendanceRecalculationBacklog;

public sealed class GetAttendanceRecalculationBacklogQueryHandler(IApplicationDbContext dbContext)
    : IRequestHandler<GetAttendanceRecalculationBacklogQuery, Result<List<AttendanceRecalculationBacklogItemDto>>>
{
    public async Task<Result<List<AttendanceRecalculationBacklogItemDto>>> Handle(GetAttendanceRecalculationBacklogQuery request, CancellationToken cancellationToken)
    {
        var backlog = await AttendanceRecalculationBacklogCalculator.GetCurrentBacklogAsync(dbContext, cancellationToken);

        if (backlog.Count == 0)
            return Result.Success(new List<AttendanceRecalculationBacklogItemDto>());

        var employeeIds = backlog.Select(b => b.EmployeeId).Distinct().ToList();
        var employeeNames = await dbContext.Employees.AsNoTracking()
            .Where(e => employeeIds.Contains(e.Id))
            .Select(e => new { e.Id, Name = e.Name.FirstName + " " + e.Name.LastName })
            .ToDictionaryAsync(e => e.Id, e => e.Name, cancellationToken);

        var result = backlog
            .OrderByDescending(b => b.DetectedAt)
            .Select(b => new AttendanceRecalculationBacklogItemDto(
                b.EmployeeId, employeeNames.GetValueOrDefault(b.EmployeeId, "Unknown"), b.AttendanceDate, b.DetectedAt))
            .ToList();

        return Result.Success(result);
    }
}
