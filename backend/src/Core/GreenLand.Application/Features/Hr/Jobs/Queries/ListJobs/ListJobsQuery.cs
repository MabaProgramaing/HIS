using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Jobs.DTOs;

namespace GreenLand.Application.Features.Hr.Jobs.Queries.ListJobs;

public sealed record ListJobsQuery(
    Guid? JobFamilyId = null,
    string? Search = null,
    bool IncludeInactive = false,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<JobDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:jobs:read";
}
