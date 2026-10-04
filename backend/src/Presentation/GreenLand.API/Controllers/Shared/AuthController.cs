using System.Security.Cryptography;
using GreenLand.API.Extensions;
using GreenLand.API.Middleware;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Shared.Auth.Commands.ChangePassword;
using GreenLand.Application.Features.Shared.Auth.Commands.DisableMfa;
using GreenLand.Application.Features.Shared.Auth.Commands.EnableMfa;
using GreenLand.Application.Features.Shared.Auth.Commands.ForgotPassword;
using GreenLand.Application.Features.Shared.Auth.Commands.Login;
using GreenLand.Application.Features.Shared.Auth.Commands.Logout;
using GreenLand.Application.Features.Shared.Auth.Commands.MarkSessionCompromised;
using GreenLand.Application.Features.Shared.Auth.Commands.RefreshAccessToken;
using GreenLand.Application.Features.Shared.Auth.Commands.ResetPassword;
using GreenLand.Application.Features.Shared.Auth.Commands.RevokeAllSessions;
using GreenLand.Application.Features.Shared.Auth.Commands.RevokeOtherSessions;
using GreenLand.Application.Features.Shared.Auth.Commands.SetupMfa;
using GreenLand.Application.Features.Shared.Auth.Commands.VerifyMfa;
using GreenLand.Application.Features.Shared.Auth.Commands.RevokeSession;
using GreenLand.Application.Features.Shared.Auth.DTOs;
using GreenLand.Application.Features.Shared.Auth.Queries.GetCurrentUserProfile;
using GreenLand.Application.Features.Shared.Auth.Queries.GetModuleUserCounts;
using GreenLand.Application.Features.Shared.Auth.Queries.GetMySessions;
using GreenLand.Application.Features.Shared.WebAuthn.Commands.BeginPasskeyLogin;
using GreenLand.Application.Features.Shared.WebAuthn.Commands.BeginPasskeyRegistration;
using GreenLand.Application.Features.Shared.WebAuthn.Commands.CompletePasskeyLogin;
using GreenLand.Application.Features.Shared.WebAuthn.Commands.CompletePasskeyRegistration;
using GreenLand.Application.Features.Shared.WebAuthn.Commands.DeletePasskey;
using GreenLand.Application.Features.Shared.WebAuthn.Queries.ListMyPasskeys;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GreenLand.API.Controllers.Shared;

[ApiController]
[Route("api/v{version:apiVersion}/auth")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AuthController(
    ISender sender, IConfiguration configuration, IWebHostEnvironment environment, IClientNetworkContextResolver networkContextResolver)
    : ControllerBase
{
    private const string RefreshTokenCookieName = "refreshToken";
    private const string CsrfCookieName = "XSRF-TOKEN";
    private const string CsrfHeaderName = "X-XSRF-TOKEN";

    public sealed record LoginRequest(string Username, string Password);
    public sealed record VerifyMfaRequest(string MfaChallengeToken, string Code);
    public sealed record EnableMfaRequest(string Code);
    public sealed record DisableMfaRequest(string CurrentPassword);
    public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);
    public sealed record CompletePasskeyRegistrationRequest(string AttestationResponseJson, string Nickname);
    public sealed record BeginPasskeyLoginRequest(string Username);
    public sealed record CompletePasskeyLoginRequest(string ChallengeToken, string AssertionResponseJson);
    public sealed record ForgotPasswordRequest(string Email);
    public sealed record ResetPasswordRequest(string Token, string NewPassword);

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetCurrentUserProfileQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Active accounts per module, for the launcher's module cards.</summary>
    [HttpGet("module-user-counts")]
    [Authorize]
    public async Task<IActionResult> ModuleUserCounts(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetModuleUserCountsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ChangePasswordCommand(request.CurrentPassword, request.NewPassword), cancellationToken);
        return result.ToActionResult(this);
    }

    [EnableRateLimiting(CredentialRateLimiting.PolicyName)]
    [HttpPost("login")]
    [AllowAnonymous] // the caller has no token yet; this is where one comes from (HIS-148)
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new LoginCommand(request.Username, request.Password, ClientIp, UserAgent),
            cancellationToken);

        if (!result.IsSuccess)
            return result.ToActionResult(this);

        if (result.Value.RequiresMfa)
            return Ok(new { requiresMfa = true, mfaChallengeToken = result.Value.MfaChallengeToken });

        return CompleteLogin(result.Value.Tokens!);
    }

    [EnableRateLimiting(CredentialRateLimiting.PolicyName)]
    [HttpPost("mfa/verify")]
    [AllowAnonymous] // second leg of login, carrying the MFA challenge token, not an access token (HIS-148)
    public async Task<IActionResult> VerifyMfa(VerifyMfaRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new VerifyMfaCommand(request.MfaChallengeToken, request.Code, ClientIp, UserAgent),
            cancellationToken);

        return result.IsSuccess ? CompleteLogin(result.Value) : result.ToActionResult(this);
    }

    [HttpPost("mfa/setup")]
    [Authorize]
    public async Task<IActionResult> SetupMfa(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SetupMfaCommand(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("mfa/enable")]
    [Authorize]
    public async Task<IActionResult> EnableMfa(EnableMfaRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new EnableMfaCommand(request.Code), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("mfa/disable")]
    [Authorize]
    public async Task<IActionResult> DisableMfa(DisableMfaRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DisableMfaCommand(request.CurrentPassword), cancellationToken);
        return result.ToActionResult(this);
    }

    [EnableRateLimiting(CredentialRateLimiting.PolicyName)]
    [HttpPost("forgot-password")]
    [AllowAnonymous] // reached by someone who cannot sign in, which is the whole point (HIS-148)
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ForgotPasswordCommand(request.Email), cancellationToken);
        return result.ToActionResult(this);
    }

    [EnableRateLimiting(CredentialRateLimiting.PolicyName)]
    [HttpPost("reset-password")]
    [AllowAnonymous] // authorised by the emailed reset token it carries (HIS-148)
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ResetPasswordCommand(request.Token, request.NewPassword), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("passkeys/register/begin")]
    [Authorize]
    public async Task<IActionResult> BeginPasskeyRegistration(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new BeginPasskeyRegistrationCommand(), cancellationToken);
        return result.IsSuccess ? Content(result.Value, "application/json") : result.ToActionResult(this);
    }

    [HttpPost("passkeys/register/complete")]
    [Authorize]
    public async Task<IActionResult> CompletePasskeyRegistration(CompletePasskeyRegistrationRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CompletePasskeyRegistrationCommand(request.AttestationResponseJson, request.Nickname), cancellationToken);

        return result.ToActionResult(this);
    }

    [HttpGet("passkeys")]
    [Authorize]
    public async Task<IActionResult> ListPasskeys(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ListMyPasskeysQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("passkeys/{id:guid}")]
    [Authorize]
    public async Task<IActionResult> DeletePasskey(Guid id, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new DeletePasskeyCommand(id), cancellationToken);
        return result.ToActionResult(this);
    }

    [EnableRateLimiting(CredentialRateLimiting.PolicyName)]
    [HttpPost("passkeys/login/begin")]
    [AllowAnonymous] // pre-authentication half of the passkey sign-in (HIS-148)
    public async Task<IActionResult> BeginPasskeyLogin(BeginPasskeyLoginRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new BeginPasskeyLoginCommand(request.Username), cancellationToken);
        return result.ToActionResult(this);
    }

    [EnableRateLimiting(CredentialRateLimiting.PolicyName)]
    [HttpPost("passkeys/login/complete")]
    [AllowAnonymous] // pre-authentication half of the passkey sign-in (HIS-148)
    public async Task<IActionResult> CompletePasskeyLogin(CompletePasskeyLoginRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new CompletePasskeyLoginCommand(request.ChallengeToken, request.AssertionResponseJson, ClientIp, UserAgent),
            cancellationToken);

        return result.IsSuccess ? CompleteLogin(result.Value) : result.ToActionResult(this);
    }

    [HttpGet("sessions")]
    [Authorize]
    public async Task<IActionResult> GetSessions(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetMySessionsQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpDelete("sessions/{sessionId:guid}")]
    [Authorize]
    public async Task<IActionResult> RevokeSession(Guid sessionId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RevokeSessionCommand(sessionId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("sessions/revoke-others")]
    [Authorize]
    public async Task<IActionResult> RevokeOtherSessions(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RevokeOtherSessionsCommand(), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("sessions/revoke-all")]
    [Authorize]
    public async Task<IActionResult> RevokeAllSessions(CancellationToken cancellationToken)
    {
        var result = await sender.Send(new RevokeAllSessionsCommand(), cancellationToken);

        if (!result.IsSuccess)
            return result.ToActionResult(this);

        // The caller's own session is among the ones just revoked -- its cookies are now dead weight.
        ClearSessionCookies();
        return NoContent();
    }

    [HttpPost("sessions/{sessionId:guid}/compromised")]
    [Authorize]
    public async Task<IActionResult> MarkSessionCompromised(Guid sessionId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new MarkSessionCompromisedCommand(sessionId), cancellationToken);
        return result.ToActionResult(this);
    }

    [HttpPost("refresh")]
    [AllowAnonymous] // silent renewal runs precisely when the access token has expired; requiring one here would
    // deadlock every session at the access-token lifetime. The refresh cookie plus the CSRF header
    // check below are this endpoint's own authorization (HIS-148)
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        if (!Request.Cookies.TryGetValue(RefreshTokenCookieName, out var refreshToken) || string.IsNullOrEmpty(refreshToken))
            return Unauthorized(new { title = "Auth.NoSession", detail = "No active session." });

        if (!IsCsrfTokenValid())
            return Unauthorized(new { title = "Auth.CsrfMismatch", detail = "CSRF token missing or invalid." });

        var result = await sender.Send(new RefreshAccessTokenCommand(refreshToken, ClientIp), cancellationToken);

        if (!result.IsSuccess)
        {
            ClearSessionCookies();
            return result.ToActionResult(this);
        }

        return CompleteLogin(result.Value);
    }

    [HttpPost("logout")]
    [AllowAnonymous] // works off the refresh cookie and clears it; an expired session must still be able to end
    // itself rather than leave its cookies behind (HIS-148)
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (Request.Cookies.TryGetValue(RefreshTokenCookieName, out var refreshToken) && !string.IsNullOrEmpty(refreshToken))
            await sender.Send(new LogoutCommand(refreshToken), cancellationToken);

        ClearSessionCookies();
        return NoContent();
    }

    private string? ClientIp => networkContextResolver.Resolve().CanonicalIp;

    private string? UserAgent => Request.Headers.UserAgent.ToString() is { Length: > 0 } value ? value : null;

    private IActionResult CompleteLogin(AuthTokensDto tokens)
    {
        SetSessionCookies(tokens.RefreshToken, tokens.RefreshTokenExpiresAt);

        return Ok(new
        {
            tokens.UserId,
            tokens.Username,
            tokens.ModuleAccess,
            tokens.AccessToken,
            tokens.AccessTokenExpiresAt
        });
    }

    private bool IsCsrfTokenValid()
    {
        if (!Request.Cookies.TryGetValue(CsrfCookieName, out var cookieValue) || string.IsNullOrEmpty(cookieValue))
            return false;

        if (!Request.Headers.TryGetValue(CsrfHeaderName, out var headerValue) || headerValue.Count == 0)
            return false;

        return CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(cookieValue),
            System.Text.Encoding.UTF8.GetBytes(headerValue.ToString()));
    }

    private void SetSessionCookies(string refreshToken, DateTimeOffset expiresAt)
    {
        var cookieDomain = configuration["Cookies:Domain"];

        var secure = !environment.IsDevelopment();

        Response.Cookies.Append(RefreshTokenCookieName, refreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            Domain = cookieDomain,
            Path = "/api/v1/auth",
            Expires = expiresAt
        });

        Response.Cookies.Append(CsrfCookieName, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), new CookieOptions
        {
            HttpOnly = false,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            Domain = cookieDomain,
            Path = "/",
            Expires = expiresAt
        });
    }

    private void ClearSessionCookies()
    {
        var cookieDomain = configuration["Cookies:Domain"];

        Response.Cookies.Delete(RefreshTokenCookieName, new CookieOptions { Domain = cookieDomain, Path = "/api/v1/auth" });
        Response.Cookies.Delete(CsrfCookieName, new CookieOptions { Domain = cookieDomain, Path = "/" });
    }
}
