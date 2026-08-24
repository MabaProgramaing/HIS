using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Jobs.DTOs;

namespace GreenLand.Application.Features.Hr.Jobs.Queries.GetJobById;

public sealed record GetJobByIdQuery(Guid Id) : IQuery<Result<JobDto>>, IRequirePermission
{
    public string PermissionCode => "hr:jobs:read";
}
