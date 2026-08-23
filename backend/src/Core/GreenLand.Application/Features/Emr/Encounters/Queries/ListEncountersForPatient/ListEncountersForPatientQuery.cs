using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Encounters.DTOs;

namespace GreenLand.Application.Features.Emr.Encounters.Queries.ListEncountersForPatient;

public sealed record ListEncountersForPatientQuery(
    Guid PatientId,
    DateTimeOffset? FromDate,
    DateTimeOffset? ToDate,
    Guid? AfterId,
    int PageSize = 20) : IQuery<Result<CursorPagedResult<EncounterDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:encounters:read";
}
