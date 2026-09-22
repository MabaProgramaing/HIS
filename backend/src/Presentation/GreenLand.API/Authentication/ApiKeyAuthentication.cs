using System.Security.Claims;
using System.Text.Encodings.Web;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Features.Integrations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;

namespace GreenLand.API.Authentication;

public static class ApiKeyAuthenticationDefaults
{
    public const string Scheme = "ApiKey";
    public const string PolicyScheme = "GreenLandAuth";
    public const string HeaderName = "X-Api-Key";

    /// <summary>Marks a principal that authenticated with an API key rather than a person's login.</summary>
    public const string AuthMethodClaim = "auth_method";
    public const string AuthMethodValue = "apikey";
    public const string ClientApplicationClaim = "client_application_id";
    public const string RateLimitClaim = "api_rate_limit";
}

public static class ApiKeyAuthenticationExtensions
{
    /// <summary>
    /// Lets a request authenticate either with a person's JWT (as always) or, when it carries an
    /// <c>X-Api-Key</c> header, as a client application. A request with a key header is judged only on the key:
    /// it does not fall back to a bearer token, so presenting a bad key can never quietly become anonymous access.
    /// </summary>
    public static IServiceCollection AddApiKeyAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(ApiKeyAuthenticationDefaults.Scheme, null)
            .AddPolicyScheme(ApiKeyAuthenticationDefaults.PolicyScheme, "JWT or API key", options =>
            {
                options.ForwardDefaultSelector = context =>
                    context.Request.Headers.ContainsKey(ApiKeyAuthenticationDefaults.HeaderName)
                        ? ApiKeyAuthenticationDefaults.Scheme
                        : JwtBearerDefaults.AuthenticationScheme;
            });

        services.Configure<AuthenticationOptions>(options =>
        {
            options.DefaultAuthenticateScheme = ApiKeyAuthenticationDefaults.PolicyScheme;
            options.DefaultChallengeScheme = ApiKeyAuthenticationDefaults.PolicyScheme;
        });

        return services;
    }
}

public sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder,
    IApiKeyAuthenticator authenticator)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggerFactory, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var presented = Request.Headers[ApiKeyAuthenticationDefaults.HeaderName].FirstOrDefault();

        var result = await authenticator.AuthenticateAsync(
            presented, Context.Connection.RemoteIpAddress?.ToString(), Context.RequestAborted);

        if (!result.Succeeded)
            return AuthenticateResult.Fail("Invalid API key.");

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, result.ClientApplicationId.ToString()),
            new(ClaimTypes.Name, $"apikey:{result.ApplicationName}"),
            new(ApiKeyAuthenticationDefaults.AuthMethodClaim, ApiKeyAuthenticationDefaults.AuthMethodValue),
            new(ApiKeyAuthenticationDefaults.ClientApplicationClaim, result.ClientApplicationId.ToString()),
        };

        if (result.RateLimitPerMinute is { } limit)
            claims.Add(new Claim(ApiKeyAuthenticationDefaults.RateLimitClaim, limit.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        claims.AddRange(result.Scopes.Select(scope => new Claim(GreenLandClaimTypes.Permission, scope)));

        var identity = new ClaimsIdentity(claims, Scheme.Name);

        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }
}
