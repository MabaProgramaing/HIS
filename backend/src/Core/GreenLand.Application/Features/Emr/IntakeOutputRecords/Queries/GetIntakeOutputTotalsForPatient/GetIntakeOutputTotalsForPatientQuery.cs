using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.IntakeOutputRecords.DTOs;

namespace GreenLand.Application.Features.Emr.IntakeOutputRecords.Queries.GetIntakeOutputTotalsForPatient;

/// <summary>
/// Generic date-range totals (spec §31 "shift totals and daily totals") -- the caller passes
/// either a shift-length or a calendar-day-length [From, To) window; the handler doesn't care
/// which, it just sums whatever falls in range.
/// </summary>
public sealed record GetIntakeOutputTotalsForPatientQuery(Guid PatientId, DateTimeOffset From, DateTimeOffset To)
    : IQuery<Result<IntakeOutputTotalsDto>>, IRequirePermission
{
    public string PermissionCode => "emr:intake-output:read";
}
