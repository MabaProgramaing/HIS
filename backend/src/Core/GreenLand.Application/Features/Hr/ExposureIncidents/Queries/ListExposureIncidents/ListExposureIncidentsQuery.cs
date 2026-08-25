using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.ExposureIncidents.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.ExposureIncidents.Queries.ListExposureIncidents;

public sealed record ListExposureIncidentsQuery(
    Guid? EmployeeId, ExposureIncidentStatus? Status, ExposureType? ExposureType, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<ExposureIncidentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:exposure-incidents:read";
}
