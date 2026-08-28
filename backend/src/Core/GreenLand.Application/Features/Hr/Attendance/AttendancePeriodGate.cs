using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Attendance;

/// <summary>
/// Spec §13.5's "closed periods cannot be silently changed" rule (P1 gap-analysis finding). Deliberately
/// called only from <c>RecordManualPunchCommandHandler</c>, <c>IngestDevicePunchesCommandHandler</c>, and
/// <c>RecalculateAttendanceCommandHandler</c> -- never from <c>ApproveAttendanceAdjustmentCommandHandler</c>,
/// which is the spec's own sanctioned "controlled adjustment record" path and must keep working on a
/// closed period exactly as before.
/// </summary>
public static class AttendancePeriodGate
{
    public static async Task<bool> IsClosedAsync(
        IUnitOfWork unitOfWork, IApplicationDbContext dbContext, Guid employeeId, DateOnly date, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(employeeId, cancellationToken);
        var position = employee is null ? null : await unitOfWork.Repository<Position>().GetByIdAsync(employee.CurrentPositionId, cancellationToken);

        if (position is null)
            return false;

        return await dbContext.AttendancePeriods.AsNoTracking().AnyAsync(
            p => p.FacilityId == position.FacilityId && p.PeriodStart <= date && p.PeriodEnd >= date
                 && (p.Status == AttendancePeriodStatus.Closed || p.Status == AttendancePeriodStatus.Exported),
            cancellationToken);
    }
}
