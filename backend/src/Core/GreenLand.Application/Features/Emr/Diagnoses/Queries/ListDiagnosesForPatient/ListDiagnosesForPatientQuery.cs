using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Diagnoses.DTOs;

namespace GreenLand.Application.Features.Emr.Diagnoses.Queries.ListDiagnosesForPatient;

public sealed record ListDiagnosesForPatientQuery(Guid PatientId, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<DiagnosisDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:diagnoses:read";
}
