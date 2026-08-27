using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkloadAssessments.DTOs;

namespace GreenLand.Application.Features.Hr.WorkloadAssessments.Queries.GetRequiredStaffingForAssessment;

public sealed record GetRequiredStaffingForAssessmentQuery(Guid AssessmentId)
    : IQuery<Result<RequiredStaffingForAssessmentDto>>, IRequirePermission
{
    public string PermissionCode => "hr:staffing:read";
}
