using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Positions.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.Positions.Queries.ListPositions;

public sealed record ListPositionsQuery(
    Guid? FacilityId = null,
    Guid? OrgUnitId = null,
    PositionStatus? Status = null,
    string? Search = null,
    bool IncludeInactive = false,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<PositionDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:positions:read";
}
