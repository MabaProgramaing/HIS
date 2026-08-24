using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Credentials.DTOs;

namespace GreenLand.Application.Features.Hr.Credentials.Queries.GetExpiringCredentials;

/// <summary>Backs the Credential Expiry Engine's alert list (spec §24) -- daysAhead is caller-supplied so the frontend can offer the spec's 180/120/90/60/30/14/7 thresholds without the backend hard-coding them.</summary>
public sealed record GetExpiringCredentialsQuery(int DaysAhead = 90, int PageNumber = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<CredentialDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:credentials:read";
}
