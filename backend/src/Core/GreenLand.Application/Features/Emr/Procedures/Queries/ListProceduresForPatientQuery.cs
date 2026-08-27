using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Procedures.DTOs;

namespace GreenLand.Application.Features.Emr.Procedures.Queries;

public sealed record ListProceduresForPatientQuery(Guid PatientId)
    : IQuery<Result<IReadOnlyList<ProcedureRecordDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:procedures:read";
}
