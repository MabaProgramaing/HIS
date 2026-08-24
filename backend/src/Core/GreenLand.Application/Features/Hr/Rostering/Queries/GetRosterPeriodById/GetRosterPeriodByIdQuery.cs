using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Rostering.DTOs;

namespace GreenLand.Application.Features.Hr.Rostering.Queries.GetRosterPeriodById;

public sealed record GetRosterPeriodByIdQuery(Guid Id) : IQuery<Result<RosterPeriodDto>>, IRequirePermission
{
    public string PermissionCode => "hr:rostering:read";
}
