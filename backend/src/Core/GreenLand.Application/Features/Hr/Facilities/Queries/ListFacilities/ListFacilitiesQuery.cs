using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Facilities.DTOs;

namespace GreenLand.Application.Features.Hr.Facilities.Queries.ListFacilities;

public sealed record ListFacilitiesQuery(
    Guid? OrganizationId = null,
    string? Search = null,
    bool IncludeInactive = false,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<FacilityDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:facilities:read";
}
