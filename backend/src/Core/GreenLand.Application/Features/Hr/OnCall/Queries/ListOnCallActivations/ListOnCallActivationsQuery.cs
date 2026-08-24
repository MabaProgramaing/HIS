using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OnCall.DTOs;

namespace GreenLand.Application.Features.Hr.OnCall.Queries.ListOnCallActivations;

public sealed record ListOnCallActivationsQuery(Guid OnCallAssignmentId) : IQuery<Result<List<OnCallActivationDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:on-call:read";
}
