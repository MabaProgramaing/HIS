using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkAuthorizations.DTOs;

namespace GreenLand.Application.Features.Hr.WorkAuthorizations.Queries.GetWorkAuthorizationById;

public sealed record GetWorkAuthorizationByIdQuery(Guid Id) : IQuery<Result<WorkAuthorizationDto>>, IRequirePermission
{
    public string PermissionCode => "hr:work-authorizations:read";
}
