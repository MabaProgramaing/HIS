using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OccupationalHealth.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Queries.ListOccupationalHealthAssessments;

public sealed record ListOccupationalHealthAssessmentsQuery(
    Guid? EmployeeId = null,
    OccupationalAssessmentType? AssessmentType = null,
    OccupationalHealthAssessmentStatus? Status = null,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<OccupationalHealthAssessmentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:occupational-health:read";
}
