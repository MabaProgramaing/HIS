using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Shared;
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

        // Ordering ("current session first, then most recently active") happens after materializing
        // rather than via OrderBy/ThenBy in SQL -- a per-user session list is a handful of rows, and
        // composing a bool-then-DateTimeOffset ORDER BY isn't portable across every provider this
        // query could run against.
        var sessions = await dbContext.Sessions
            .AsNoTracking()
            .Where(s => s.AppUserId == userId && s.Status == SessionStatus.Active)
            .Select(s => new SessionDto(
                s.Id,
                s.Id == currentUser.SessionId,
                s.Status.ToString(),
                new SessionDeviceDto(s.Browser, s.BrowserVersion, s.OperatingSystem, s.OperatingSystemVersion, s.DeviceType.ToString()),
                new SessionNetworkDto(s.LastClientIp),
                s.AuthenticatedAtUtc,
                s.LastSeenAtUtc,
                s.AbsoluteExpiresAtUtc,
                s.AuthenticationMethod,
                s.MfaCompleted))
            .ToListAsync(cancellationToken);

        var ordered = sessions
            .OrderByDescending(s => s.IsCurrent)
            .ThenByDescending(s => s.LastSeenAt)
            .ToList();

        return Result.Success<IReadOnlyCollection<SessionDto>>(ordered);
    }
}
