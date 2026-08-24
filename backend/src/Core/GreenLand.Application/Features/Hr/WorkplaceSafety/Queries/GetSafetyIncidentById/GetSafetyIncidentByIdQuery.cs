using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkplaceSafety.DTOs;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Queries.GetSafetyIncidentById;

public sealed record GetSafetyIncidentByIdQuery(Guid Id) : IQuery<Result<SafetyIncidentDto>>, IRequirePermission
{
    public string PermissionCode => "hr:workplace-safety:read";
}
