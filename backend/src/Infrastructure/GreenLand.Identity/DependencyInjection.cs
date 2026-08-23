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

        services.AddAuthorization();

        return services;
    }
}
