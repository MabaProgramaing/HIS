using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Applications.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Applications.Queries.ListApplications;

public sealed record ListApplicationsQuery(
    Guid? RequisitionId = null,
    Guid? CandidateId = null,
    ApplicationStage? Stage = null,
    bool? IsActive = null,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<JobApplicationDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:applications:read";
}
