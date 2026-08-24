using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExposureIncidents.DTOs;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Queries.GetExposureIncidentById;

public sealed record GetExposureIncidentByIdQuery(Guid Id) : IQuery<Result<ExposureIncidentDto>>, IRequirePermission
{
    public string PermissionCode => "hr:exposure-incidents:read";
}
