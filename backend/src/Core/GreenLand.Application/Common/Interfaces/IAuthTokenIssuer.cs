using GreenLand.Application.Features.Shared.Auth.DTOs;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Common.Interfaces;

/// <summary>Context describing how/where a new session is being established, gathered once by the caller so IAuthTokenIssuer stays a single-purpose "mint everything" call.</summary>
public sealed record NewSessionContext(string? ClientIp, string? UserAgent, string AuthenticationMethod, bool MfaCompleted);

/// <summary>
/// Starts a brand-new session (access token + a new refresh-token family + a new Session row) for a
/// user who has already fully authenticated — shared by password-only login, post-MFA-verification
/// login, and passkey login, which all end at exactly the same place. Refresh-token rotation
/// (continuing an existing family/session) is deliberately not handled here; that stays in
/// RefreshAccessTokenCommandHandler.
/// </summary>
public interface IAuthTokenIssuer
{
    Task<AuthTokensDto> IssueNewSessionAsync(AppUser user, NewSessionContext context, CancellationToken cancellationToken = default);
}
