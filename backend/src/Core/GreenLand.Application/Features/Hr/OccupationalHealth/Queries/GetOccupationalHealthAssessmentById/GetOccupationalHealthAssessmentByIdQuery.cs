using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OccupationalHealth.DTOs;

namespace GreenLand.Application.Features.Hr.OccupationalHealth.Queries.GetOccupationalHealthAssessmentById;

public sealed record GetOccupationalHealthAssessmentByIdQuery(Guid Id) : IQuery<Result<OccupationalHealthAssessmentDto>>, IRequirePermission
{
    public string PermissionCode => "hr:occupational-health:read";
}
