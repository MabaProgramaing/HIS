namespace GreenLand.Application.Features.Shared.Auth.DTOs;

/// <summary>
/// Either a completed login (Tokens set) or a pending MFA challenge (MfaChallengeToken set) —
/// never both. The MFA challenge token is a short-lived, single-use Redis-backed opaque value,
/// not a JWT; it proves the password step already succeeded without granting any access itself.
/// </summary>
public sealed record LoginResultDto(bool RequiresMfa, string? MfaChallengeToken, AuthTokensDto? Tokens);
