using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.LaboratoryResults.DTOs;

namespace GreenLand.Application.Features.Emr.LaboratoryResults.Queries.ListLaboratoryResultsForPatient;

public sealed record ListLaboratoryResultsForPatientQuery(Guid PatientId, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<LaboratoryResultDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:lab-results:read";
}
