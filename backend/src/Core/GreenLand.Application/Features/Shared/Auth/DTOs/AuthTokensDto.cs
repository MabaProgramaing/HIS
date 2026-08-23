namespace GreenLand.Application.Features.Shared.Auth.DTOs;

public sealed record AuthTokensDto(
    Guid UserId,
    string Username,
    IReadOnlyCollection<string> ModuleAccess,
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);
