using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Common.Interfaces;

public sealed record AccessTokenResult(string Token, DateTimeOffset ExpiresAt);

public interface IJwtTokenService
{
    TimeSpan RefreshTokenLifetime { get; }

    AccessTokenResult GenerateAccessToken(AppUser user, Guid sessionId, IReadOnlyCollection<string> permissions);

    string GenerateRefreshToken();

    string HashRefreshToken(string refreshToken);
}
