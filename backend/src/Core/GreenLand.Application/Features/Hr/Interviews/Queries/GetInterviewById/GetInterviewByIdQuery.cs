using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Interviews.DTOs;

namespace GreenLand.Application.Features.Hr.Interviews.Queries.GetInterviewById;

public sealed record GetInterviewByIdQuery(Guid Id) : IQuery<Result<InterviewDto>>, IRequirePermission
{
    public string PermissionCode => "hr:interviews:read";
}
