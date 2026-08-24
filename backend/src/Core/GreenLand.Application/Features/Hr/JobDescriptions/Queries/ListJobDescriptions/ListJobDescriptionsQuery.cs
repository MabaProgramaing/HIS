using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.JobDescriptions.DTOs;

namespace GreenLand.Application.Features.Hr.JobDescriptions.Queries.ListJobDescriptions;

public sealed record ListJobDescriptionsQuery(Guid JobId) : IQuery<Result<List<JobDescriptionDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:job-descriptions:read";
}
