using GreenLand.Application.Common.Specifications;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Attendance.Specifications;

public sealed class AttendanceRecordByEmployeeAndDateSpec : BaseSpecification<AttendanceRecord>
{
    public AttendanceRecordByEmployeeAndDateSpec(Guid employeeId, DateOnly attendanceDate)
        : base(r => r.EmployeeId == employeeId && r.AttendanceDate == attendanceDate)
    {
    }
}
