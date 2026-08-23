using GreenLand.Application.Features.Shared.Auth.DTOs;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Common.Interfaces;

/// <summary>
/// Starts a brand-new session (access token + a new refresh-token family) for a user who has
/// already fully authenticated — shared by password-only login and post-MFA-verification login,
/// which both end at exactly the same place. Refresh-token rotation (continuing an existing
/// family) is deliberately not handled here; that stays in RefreshAccessTokenCommandHandler.
/// </summary>
public interface IAuthTokenIssuer
{
    Task<AuthTokensDto> IssueNewSessionAsync(AppUser user, string? ipAddress, CancellationToken cancellationToken = default);
}
