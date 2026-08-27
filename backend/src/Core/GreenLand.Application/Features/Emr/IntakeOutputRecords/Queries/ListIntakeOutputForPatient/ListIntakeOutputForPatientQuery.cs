using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.IntakeOutputRecords.DTOs;

namespace GreenLand.Application.Features.Emr.IntakeOutputRecords.Queries.ListIntakeOutputForPatient;

public sealed record ListIntakeOutputForPatientQuery(Guid PatientId, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<IntakeOutputRecordDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:intake-output:read";
}
