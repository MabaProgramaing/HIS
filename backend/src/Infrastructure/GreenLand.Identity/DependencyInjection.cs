using Microsoft.AspNetCore.Authorization;
using System.Text;
using Fido2NetLib;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Identity.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace GreenLand.Identity;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentity(this IServiceCollection services, IConfiguration configuration)
    {
        var jwtSettings = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
            ?? throw new InvalidOperationException("Jwt configuration section is missing.");

        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));

        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();
        services.AddSingleton<ITotpService, TotpService>();
        services.AddScoped<IAuthTokenIssuer, AuthTokenIssuer>();
        services.AddSingleton<IUserAgentParser, UserAgentParser>();

        var webAuthnSettings = configuration.GetSection(WebAuthnSettings.SectionName).Get<WebAuthnSettings>()
            ?? throw new InvalidOperationException("WebAuthn configuration section is missing.");

        services.AddSingleton(new Fido2Configuration
        {
            ServerDomain = webAuthnSettings.ServerDomain,
            ServerName = webAuthnSettings.ServerName,
            Origins = webAuthnSettings.Origins.ToHashSet()
        });
        services.AddSingleton<IFido2>(sp => new Fido2(sp.GetRequiredService<Fido2Configuration>()));
        services.AddScoped<IWebAuthnService, WebAuthnService>();

        services.Configure<AppLinkSettings>(configuration.GetSection(AppLinkSettings.SectionName));
        services.AddSingleton<IAppLinkBuilder, AppLinkBuilder>();

        services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtSettings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtSettings.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Secret)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

        // The backstop (HIS-148). Every endpoint in this API is decided today, but that is kept by
        // 297 separate decisions, and ASP.NET's default is that a controller with no [Authorize] is
        // ANONYMOUS. The 298th controller is one forgotten attribute away from being open, and
        // nothing in the build, the tests or CI would have said so.
        //
        // A fallback policy inverts that default: an endpoint that declares no authorization of its
        // own now requires an authenticated user. It applies ONLY where nothing else is declared, so
        // every existing [Authorize] keeps its own policy and behaves exactly as before, and anything
        // that genuinely must stay open says so with [AllowAnonymous] rather than by silence.
        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();
        });

        return services;
    }
}
