using System.Security.Cryptography;
using GreenLand.API.Extensions;
using GreenLand.Application.Features.Shared.Auth.Commands.Login;
using GreenLand.Application.Features.Shared.Auth.Commands.Logout;
using GreenLand.Application.Features.Shared.Auth.Commands.RefreshAccessToken;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace GreenLand.API.Controllers.Shared;

[ApiController]
[Route("api/v{version:apiVersion}/auth")]
[Asp.Versioning.ApiVersion(1.0)]
public sealed class AuthController(ISender sender, IConfiguration configuration, IWebHostEnvironment environment) : ControllerBase
{
    private const string RefreshTokenCookieName = "refreshToken";
    private const string CsrfCookieName = "XSRF-TOKEN";
    private const string CsrfHeaderName = "X-XSRF-TOKEN";

    public sealed record LoginRequest(string Username, string Password);

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new LoginCommand(request.Username, request.Password, HttpContext.Connection.RemoteIpAddress?.ToString()),
            cancellationToken);

        if (!result.IsSuccess)
            return result.ToActionResult(this);

        var tokens = result.Value;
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

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        if (!Request.Cookies.TryGetValue(RefreshTokenCookieName, out var refreshToken) || string.IsNullOrEmpty(refreshToken))
            return Unauthorized(new { title = "Auth.NoSession", detail = "No active session." });

        if (!IsCsrfTokenValid())
            return Unauthorized(new { title = "Auth.CsrfMismatch", detail = "CSRF token missing or invalid." });

        var result = await sender.Send(
            new RefreshAccessTokenCommand(refreshToken, HttpContext.Connection.RemoteIpAddress?.ToString()),
            cancellationToken);

        if (!result.IsSuccess)
        {
            ClearSessionCookies();
            return result.ToActionResult(this);
        }

        var tokens = result.Value;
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

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (Request.Cookies.TryGetValue(RefreshTokenCookieName, out var refreshToken) && !string.IsNullOrEmpty(refreshToken))
            await sender.Send(new LogoutCommand(refreshToken), cancellationToken);

        ClearSessionCookies();
        return NoContent();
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
