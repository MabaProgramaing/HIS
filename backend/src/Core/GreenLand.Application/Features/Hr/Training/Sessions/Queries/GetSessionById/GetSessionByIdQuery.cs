using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Training.DTOs;

namespace GreenLand.Application.Features.Hr.Training.Sessions.Queries.GetSessionById;

public sealed record GetSessionByIdQuery(Guid Id) : IQuery<Result<TrainingSessionDto>>, IRequirePermission
{
    public string PermissionCode => "hr:training:read";
}
