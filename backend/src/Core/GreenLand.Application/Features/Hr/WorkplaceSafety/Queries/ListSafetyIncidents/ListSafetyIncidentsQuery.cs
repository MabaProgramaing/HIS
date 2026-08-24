using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkplaceSafety.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.WorkplaceSafety.Queries.ListSafetyIncidents;

public sealed record ListSafetyIncidentsQuery(
    Guid? FacilityId, SafetyIncidentStatus? Status, SafetyIncidentType? IncidentType, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<SafetyIncidentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:workplace-safety:read";
}
