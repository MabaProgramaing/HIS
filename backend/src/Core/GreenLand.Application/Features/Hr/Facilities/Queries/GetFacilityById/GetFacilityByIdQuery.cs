using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Facilities.DTOs;

namespace GreenLand.Application.Features.Hr.Facilities.Queries.GetFacilityById;

public sealed record GetFacilityByIdQuery(Guid Id) : IQuery<Result<FacilityDto>>, IRequirePermission
{
    public string PermissionCode => "hr:facilities:read";
}
