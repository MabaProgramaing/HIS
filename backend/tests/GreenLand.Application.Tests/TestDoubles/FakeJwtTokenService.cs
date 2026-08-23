using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Tests.TestDoubles;

public sealed class FakeJwtTokenService : IJwtTokenService
{
    public TimeSpan RefreshTokenLifetime => TimeSpan.FromDays(7);

    public List<IReadOnlyCollection<string>> IssuedPermissionSets { get; } = [];

    public AccessTokenResult GenerateAccessToken(AppUser user, Guid sessionId, IReadOnlyCollection<string> permissions)
    {
        IssuedPermissionSets.Add(permissions);
        return new AccessTokenResult($"access-token-for-{user.Id}", DateTimeOffset.UtcNow.AddMinutes(15));
    }

    public string GenerateRefreshToken() => $"refresh-{Guid.NewGuid()}";

    public string HashRefreshToken(string refreshToken) => $"hashed-{refreshToken}";
}
