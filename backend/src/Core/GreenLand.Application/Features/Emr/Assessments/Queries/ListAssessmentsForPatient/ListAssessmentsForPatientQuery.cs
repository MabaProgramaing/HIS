using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.Assessments.DTOs;

namespace GreenLand.Application.Features.Emr.Assessments.Queries.ListAssessmentsForPatient;

public sealed record ListAssessmentsForPatientQuery(Guid PatientId, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<AssessmentDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:assessments:read";
}
