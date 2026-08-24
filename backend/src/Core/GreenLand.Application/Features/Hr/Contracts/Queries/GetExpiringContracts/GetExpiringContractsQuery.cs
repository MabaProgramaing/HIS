using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Contracts.DTOs;

namespace GreenLand.Application.Features.Hr.Contracts.Queries.GetExpiringContracts;

/// <summary>
/// Active contracts whose end date falls within the next <see cref="DaysAhead"/> days -- the "generate
/// expiration alerts" requirement from spec §19, exposed as a pull-based query rather than a push
/// notification since the notification/escalation engine (spec §100-105) doesn't exist yet.
/// </summary>
public sealed record GetExpiringContractsQuery(int DaysAhead = 30, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<ContractDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:contracts:read";
}
