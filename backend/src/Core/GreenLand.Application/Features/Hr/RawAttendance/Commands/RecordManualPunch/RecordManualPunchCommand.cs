using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.RawAttendance.Commands.RecordManualPunch;

/// <summary>A single device-free punch -- HR entering a forgotten punch, or a future web/mobile
/// self-service clock (spec §32's "Mobile attendance", "Web attendance", "Manual attendance"). Unlike
/// <see cref="GreenLand.Application.Features.Hr.RawAttendance.Commands.IngestDevicePunches.IngestDevicePunchesCommand"/>
/// this has no device to normalize against, so the caller states the source directly.</summary>
public sealed record RecordManualPunchCommand(Guid EmployeeId, DateTimeOffset PunchTimestamp, PunchType PunchType, AttendanceSource Source, string? Location)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:attendance:write";
}
