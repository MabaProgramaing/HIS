using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.JobFamilies.DTOs;

namespace GreenLand.Application.Features.Hr.JobFamilies.Queries.ListJobFamilies;

public sealed record ListJobFamiliesQuery(bool IncludeInactive = false)
    : IQuery<Result<IReadOnlyList<JobFamilyDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:job-families:read";
}
