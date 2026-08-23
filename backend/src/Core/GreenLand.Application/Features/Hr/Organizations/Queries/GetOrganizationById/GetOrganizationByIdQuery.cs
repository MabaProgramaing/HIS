using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Organizations.DTOs;

namespace GreenLand.Application.Features.Hr.Organizations.Queries.GetOrganizationById;

public sealed record GetOrganizationByIdQuery(Guid Id) : IQuery<Result<OrganizationDto>>, IRequirePermission
{
    public string PermissionCode => "hr:organizations:read";
}
