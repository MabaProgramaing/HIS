using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Shared.Auth.Queries.GetMySessions;

public sealed class GetMySessionsQueryHandler(IApplicationDbContext dbContext, ICurrentUserService currentUser)
    : IRequestHandler<GetMySessionsQuery, Result<IReadOnlyCollection<SessionDto>>>
{
    public async Task<Result<IReadOnlyCollection<SessionDto>>> Handle(GetMySessionsQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } userId)
            return Result.Failure<IReadOnlyCollection<SessionDto>>(Error.Unauthorized("Auth.Unauthenticated", "Authentication is required."));

        // RefreshToken.IsActive is computed (RevokedAt/ExpiresAt vs. DateTimeOffset.UtcNow), not
        // SQL-translatable, so grouping into sessions happens in memory after a small per-user fetch.
        var tokens = await dbContext.RefreshTokens
            .AsNoTracking()
            .Where(t => t.AppUserId == userId)
            .ToListAsync(cancellationToken);

        var sessions = tokens
            .GroupBy(t => t.FamilyId)
            .Where(family => family.Any(t => t.IsActive))
            .Select(family =>
            {
                var active = family.First(t => t.IsActive);
                return new SessionDto(family.Key, family.Min(t => t.CreatedAt), active.ExpiresAt, active.CreatedByIp);
            })
            .OrderByDescending(s => s.StartedAt)
            .ToList();

        return Result.Success<IReadOnlyCollection<SessionDto>>(sessions);
    }
}
