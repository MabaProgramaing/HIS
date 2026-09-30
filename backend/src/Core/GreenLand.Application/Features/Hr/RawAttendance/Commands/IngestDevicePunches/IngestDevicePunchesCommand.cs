using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.RawAttendance.Commands.IngestDevicePunches;

public sealed record IngestPunchItem(Guid EmployeeId, DateTimeOffset PunchTimestamp, PunchType PunchType, string? Location, string? RawData);

/// <summary>The normalized ingestion point every biometric vendor adapter (or an offline import batch)
/// calls -- the "device abstraction" spec §134 asks for is the fact that nothing downstream of this
/// command ever needs to know which vendor a punch came from.
///
/// <para>
/// <b><c>ImportBatchId</c> is the caller's idempotency key (HIS-192).</b> Supply one and the same batch
/// cannot be ingested twice: a re-POST whose first response the adapter never saw is refused with
/// <c>RawAttendanceTransaction.DuplicateImportBatch</c> rather than recorded again. Leave it null and no
/// such claim is made, which is what the manual and single-punch paths do. It was stored and indexed but
/// read by nothing until HIS-192; a key nobody reads documents an intent the code does not implement.
/// </para>
/// </summary>
public sealed record IngestDevicePunchesCommand(Guid DeviceId, Guid? ImportBatchId, List<IngestPunchItem> Punches) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:attendance:write";
}
