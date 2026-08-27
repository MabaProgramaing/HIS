using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkAuthorizations.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.WorkAuthorizations.Queries.ListWorkAuthorizations;

public sealed record ListWorkAuthorizationsQuery(
    Guid? EmployeeId = null,
    WorkAuthorizationStatus? Status = null,
    bool CurrentVersionOnly = true,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<WorkAuthorizationDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:work-authorizations:read";
}
