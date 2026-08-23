using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.OrgUnits.DTOs;

namespace GreenLand.Application.Features.Hr.OrgUnits.Queries.ListOrgUnits;

/// <summary>
/// Lists org units within a facility. Pass <paramref name="ParentId"/> to list only the direct
/// children of one node (frontend builds the tree lazily level by level), or <paramref name="RootsOnly"/>
/// to list only top-level nodes; leave both unset to list every org unit in the facility flat.
/// </summary>
public sealed record ListOrgUnitsQuery(
    Guid FacilityId,
    Guid? ParentId = null,
    bool RootsOnly = false,
    string? Search = null,
    bool IncludeInactive = false,
    int PageNumber = 1,
    int PageSize = 50) : IQuery<Result<PagedResult<OrgUnitDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:org-units:read";
}
