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
    /// <summary>
    /// The shortest signing secret this application will start with (HIS-185). 256 bits, because that is
    /// HMAC-SHA256's key size; see the check in <see cref="AddIdentity"/> for why it is counted in
    /// characters.
    /// </summary>
    public const int MinimumJwtSecretLength = 32;

    /// <summary>
    /// The signing secret this repository ships in <c>appsettings.Development.json</c>, so Production can
    /// refuse to start on it (HIS-195).
    ///
    /// <para>
    /// <b>It is duplicated here, and that duplication is tested rather than trusted.</b> Keeping the value
    /// beside the guard is the sibling product's answer and the right one -- this assembly has no business
    /// reading the API project's configuration files at startup -- but it means the constant and the JSON
    /// must stay equal with nothing in the application enforcing it. What enforces it is
    /// <c>JwtSecretDevelopmentValueTests</c>, which reads <c>appsettings.Development.json</c> from disk and
    /// asserts the two are the same string. Change the dev secret without changing this, and the build goes
    /// red naming both.
    /// </para>
    /// </summary>
    public const string KnownDevelopmentSecret = "dev-only-local-secret-key-do-not-use-in-production-32chars-min";

    /// <param name="environmentName">
    /// The host's environment, as <c>IHostEnvironment.EnvironmentName</c> reports it. Passed in rather than
    /// read from <paramref name="configuration"/> (HIS-195): the host keeps the environment in its own
    /// configuration under more than one key depending on how it was launched, and a guard that silently
    /// resolves nothing would be a guard that silently does not run. A required parameter cannot be
    /// forgotten at the call site.
    /// </param>
    public static IServiceCollection AddIdentity(this IServiceCollection services, IConfiguration configuration, string environmentName)
    {
        var jwtSettings = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
            ?? throw new InvalidOperationException("Jwt configuration section is missing.");

        // Presence was already enforced twice -- the null check above, and JwtSettings declaring Issuer,
        // Audience and Secret as `required`, so the binder refuses a present-but-incomplete section. What
        // nothing checked was whether the secret is long enough to be worth signing with: a six-character
        // secret started the application normally (HIS-185).
        //
        // 32 is not a taste: tokens are signed HS256 (JwtTokenService), and HMAC-SHA256's key is a
        // 256-bit = 32-byte quantity. A shorter key is zero-padded to that length, so the entropy it
        // advertises is not the entropy it has. Both sibling products landed on the same number.
        //
        // Characters rather than bytes, deliberately and conservatively: Encoding.UTF8.GetBytes turns a
        // non-ASCII character into more than one byte, so a secret passing this is at least 32 bytes and
        // possibly more. The error message names the number, because a failure a deployer cannot act on
        // is the reason to state it.
        if (jwtSettings.Secret.Length < MinimumJwtSecretLength)
        {
            throw new InvalidOperationException(
                $"Jwt:Secret must be at least {MinimumJwtSecretLength} characters; it is "
                + $"{jwtSettings.Secret.Length}. Tokens are signed with HMAC-SHA256, whose key is 256 bits, "
                + "so a shorter secret is padded and provides less protection than its length suggests.");
        }

        // The dev secret is in this repository, so anybody who can read the repository can sign a token
        // that a deployment running on it will accept (HIS-195). What stood between that and production was
        // only that appsettings.Development.json loads under ASPNETCORE_ENVIRONMENT=Development -- which
        // holds exactly as long as nobody deploys with that variable set, the case this guard exists for.
        //
        // The comparison is trimmed and case-insensitive. Exact equality would be defeated by a copy that
        // picked up a trailing newline from a shell here-doc or an editor, which is the realistic way this
        // value gets moved around -- and no legitimate secret is this string in another case. It does NOT
        // catch a secret derived from this one by changing a character; nothing short of entropy analysis
        // would, and a guard that claimed to would be worse than one that says what it checks.
        //
        // Ordered after the length check deliberately: a short secret is wrong in every environment, and
        // HIS-185's message is the more useful one when both apply.
        if (string.Equals(environmentName, "Production", StringComparison.OrdinalIgnoreCase)
            && string.Equals(jwtSettings.Secret.Trim(), KnownDevelopmentSecret, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Jwt:Secret is the development secret committed to this repository, and this application is "
                + "running in Production. Anybody with access to the source can mint tokens it would accept. "
                + "Set Jwt:Secret to a value generated for this deployment -- at least "
                + $"{MinimumJwtSecretLength} characters -- through an environment variable or the secret "
                + "store, not through appsettings.");
        }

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
