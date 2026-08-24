using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.RawAttendance.Commands.IngestDevicePunches;

public sealed record IngestPunchItem(Guid EmployeeId, DateTimeOffset PunchTimestamp, PunchType PunchType, string? Location, string? RawData);

/// <summary>The normalized ingestion point every biometric vendor adapter (or an offline import batch)
/// calls -- the "device abstraction" spec §134 asks for is the fact that nothing downstream of this
/// command ever needs to know which vendor a punch came from.</summary>
public sealed record IngestDevicePunchesCommand(Guid DeviceId, Guid? ImportBatchId, List<IngestPunchItem> Punches) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:attendance:write";
}
