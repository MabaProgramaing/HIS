using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Emr.WoundAssessments.DTOs;

namespace GreenLand.Application.Features.Emr.WoundAssessments.Queries.ListWoundAssessmentsForPatient;

public sealed record ListWoundAssessmentsForPatientQuery(Guid PatientId, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<WoundAssessmentDto>>>, IRequirePermission
{
    public string PermissionCode => "emr:wound-assessments:read";
}
