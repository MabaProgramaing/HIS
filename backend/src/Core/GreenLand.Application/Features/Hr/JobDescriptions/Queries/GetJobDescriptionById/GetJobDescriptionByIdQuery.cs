using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.JobDescriptions.DTOs;

namespace GreenLand.Application.Features.Hr.JobDescriptions.Queries.GetJobDescriptionById;

public sealed record GetJobDescriptionByIdQuery(Guid Id) : IQuery<Result<JobDescriptionDto>>, IRequirePermission
{
    public string PermissionCode => "hr:job-descriptions:read";
}
