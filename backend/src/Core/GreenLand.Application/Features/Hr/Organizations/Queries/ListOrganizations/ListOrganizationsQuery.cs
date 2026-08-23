using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Organizations.DTOs;

namespace GreenLand.Application.Features.Hr.Organizations.Queries.ListOrganizations;

public sealed record ListOrganizationsQuery(
    string? Search = null,
    bool IncludeInactive = false,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<OrganizationDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:organizations:read";
}
