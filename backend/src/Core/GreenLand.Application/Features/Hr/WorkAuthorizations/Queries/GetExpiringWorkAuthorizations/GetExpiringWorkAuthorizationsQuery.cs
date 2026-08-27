using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.WorkAuthorizations.DTOs;

namespace GreenLand.Application.Features.Hr.WorkAuthorizations.Queries.GetExpiringWorkAuthorizations;

/// <summary>Backs the manual "who's expiring soon" lookup, mirroring GetExpiringCredentialsQuery
/// (spec §24-style expiry lookahead) -- the same data WorkAuthorizationExpiryNotificationJob scans daily.</summary>
public sealed record GetExpiringWorkAuthorizationsQuery(int DaysAhead = 30, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<WorkAuthorizationDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:work-authorizations:read";
}
