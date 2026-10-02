using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations.ClientApplications.Queries.ListClientApplications;

public sealed class ListClientApplicationsQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ListClientApplicationsQuery, Result<IReadOnlyList<ClientApplicationDto>>>
{
    public async Task<Result<IReadOnlyList<ClientApplicationDto>>> Handle(
        ListClientApplicationsQuery request, CancellationToken cancellationToken)
    {
        var applications = await dbContext.ClientApplications.AsNoTracking().OrderBy(a => a.Name).ToListAsync(cancellationToken);
        // Ordered client-side: the SQLite test fixture cannot ORDER BY a DateTimeOffset column.
        var keys = (await dbContext.ApiKeys.AsNoTracking().ToListAsync(cancellationToken)).OrderByDescending(k => k.IssuedAt).ToList();
        var now = dateTimeProvider.UtcNow;

        var result = applications
            .Select(a => new ClientApplicationDto(
                a.Id, a.Name, a.Description, a.IsActive, a.Scopes,
                keys.Where(k => k.ClientApplicationId == a.Id)
                    .Select(k => new ApiKeySummaryDto(
                        k.Id, k.KeyPrefix, k.Label, k.IssuedAt, k.ExpiresAt, k.RevokedAt, k.RevokedReason, k.LastUsedAt,
                        k.IsRevoked ? "Revoked" : k.IsUsable(now) ? "Active" : "Expired"))
                    .ToList(),
                a.AllowedIpRanges, a.RateLimitPerMinute))
            .ToList();

        return Result.Success<IReadOnlyList<ClientApplicationDto>>(result);
    }
}
