using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OccupationalHealth.DTOs;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Queries.GetDueOccupationalHealthAssessments;

/// <summary>Completed assessments whose <see cref="Domain.Entities.Hr.OccupationalHealthAssessment.NextAssessmentDueDate"/> falls within the next <see cref="DaysAhead"/> days -- the same real, callable expiry-engine pattern as <c>GetExpiringCredentialsQuery</c>, never a fake background job.</summary>
public sealed record GetDueOccupationalHealthAssessmentsQuery(int DaysAhead = 90, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<OccupationalHealthAssessmentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:occupational-health:read";
}
