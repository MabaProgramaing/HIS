using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkforceEstablishments.DTOs;

namespace GreenLand.Application.Features.Hr.WorkforceEstablishments.Queries.ListWorkforceEstablishments;

public sealed record ListWorkforceEstablishmentsQuery(
    Guid? FacilityId = null,
    Guid? OrgUnitId = null,
    bool IncludeInactive = false,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<WorkforceEstablishmentDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:workforce-establishments:read";
}
