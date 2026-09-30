using System.Net;
using System.Reflection;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Http;
using GreenLand.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace GreenLand.API.Tests.Middleware;

/// <summary>
/// An endpoint that declares no authorization of its own is denied (HIS-148).
///
/// <para>
/// <b>What was missing.</b> Every endpoint in this API is decided today, but that is kept by 297
/// separate decisions, and ASP.NET's default is that a controller with no <c>[Authorize]</c> is
/// <b>anonymous</b>. The 298th controller was one forgotten attribute away from being open, and
/// nothing in the build, the tests or CI would have said so.
/// </para>
///
/// <para>
/// <b>What building it found.</b> The premise was that all 297 controllers carry <c>[Authorize]</c>
/// and <c>AllowAnonymous</c> appears nowhere. That was measured by grepping file CONTENTS, which
/// counts method-level attributes too. <c>AuthController</c> matched the grep while its CLASS is
/// unattributed: it decides per action, and eight of those actions — login, MFA verify, forgot and
/// reset password, both passkey-login legs, refresh and logout — have to answer before the caller
/// holds a token. Under the fallback and without <c>[AllowAnonymous]</c>, signing in would itself
/// have required a token: nobody could ever obtain one.
/// </para>
///
/// <para>
/// <b>Why these tests are shaped this way.</b> The obvious proof — a <c>WebApplicationFactory</c> over
/// the real application — would pull the whole DI graph including the <c>DbContext</c>, which would
/// make this project's Verify need a database and break owner rule R-002. So the two halves are
/// tested separately and neither needs a host of ours: one asserts that <b>our own registration</b>
/// produces the policy, the other runs a <b>minimal pipeline</b> to show what that policy does to an
/// unattributed endpoint.
/// </para>
/// </summary>
public class AuthorizationFallbackTests
{
    // ---- Half one: our registration actually sets the policy ---------------------------------------

    [Fact]
    public void TheIdentityRegistration_SetsAFallbackPolicyRequiringAnAuthenticatedUser()
    {
        var options = ResolveAuthorizationOptions();

        Assert.NotNull(options.FallbackPolicy);

        // The policy has to require an authenticated user; a fallback that demanded nothing would
        // satisfy "a policy exists" and leave the default wide open.
        var requirement = Assert.Single(options.FallbackPolicy!.Requirements);
        Assert.IsType<DenyAnonymousAuthorizationRequirement>(requirement);
    }

    [Fact]
    public void TheDefaultPolicy_IsLeftAlone_SoExistingAttributesBehaveExactlyAsBefore()
    {
        // The fallback applies only where nothing else is declared. Changing the default policy would
        // silently re-interpret all 297 existing [Authorize] attributes, which this task must not do.
        var options = ResolveAuthorizationOptions();

        var requirement = Assert.Single(options.DefaultPolicy.Requirements);
        Assert.IsType<DenyAnonymousAuthorizationRequirement>(requirement);
    }

    // ---- Half two: what that policy does to an endpoint that declares nothing -----------------------

    [Fact]
    public async Task AnEndpointThatDeclaresNothing_IsRefused_RatherThanExecuting()
    {
        var executed = false;

        using var host = await PipelineAsync(endpoints =>
            endpoints.MapGet("/unattributed", () =>
            {
                executed = true;
                return Results.Ok("reached");
            }));

        var response = await host.GetTestClient().GetAsync("/unattributed");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        // The point is not the status code but that the handler never ran: a 401 after the work has
        // happened would still have leaked whatever the endpoint does.
        Assert.False(executed, "the unattributed endpoint executed before being refused");
    }

    [Fact]
    public async Task AnEndpointThatSaysAllowAnonymous_StillAnswers()
    {
        // This is how the health probes stay reachable under the fallback. deploy.yml waits on
        // `curl -sf http://localhost:8080/health/ready` with no token, so if AllowAnonymous stopped
        // working the rollout would never complete.
        using var host = await PipelineAsync(endpoints =>
            endpoints.MapGet("/open", () => Results.Ok("reached")).AllowAnonymous());

        var response = await host.GetTestClient().GetAsync("/open");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // ---- Half three: the backstop has not become a crutch -------------------------------------------

    [Fact]
    public void EveryAction_StillDeclaresItsOwnAuthorization()
    {
        // The fallback is a backstop, not a licence to stop attributing endpoints: an attribute says
        // WHICH policy applies, while the fallback only says "someone". If this ever fails, an action
        // is relying on the backstop and is authenticated but not authorized.
        //
        // This asks the question per ACTION rather than per controller, because a controller is not the
        // unit that carries the decision. AuthController proves it: it has no class-level attribute at
        // all and attributes each of its actions instead, and an earlier, class-level-only version of
        // this test reported it as undeclared when in fact every one of its actions is decided.
        var controllers = typeof(Program).Assembly.GetTypes()
            .Where(type => typeof(ControllerBase).IsAssignableFrom(type))
            .Where(type => type is { IsAbstract: false, IsPublic: true })
            .ToList();

        Assert.True(controllers.Count > 200, $"only {controllers.Count} controllers were found; the scan has probably stopped matching");

        var undeclared = controllers
            .Where(type => !Declares(type))
            .SelectMany(type => Actions(type).Where(action => !Declares(action)).Select(action => $"{type.FullName}.{action.Name}"))
            .ToList();

        Assert.True(undeclared.Count == 0, "these actions declare no authorization, at their own level or their controller's: " + string.Join(", ", undeclared));
    }

    [Fact]
    public void AuthControllersPreAuthenticationActions_AreOpenOneByOne_NotByOpeningTheController()
    {
        // Eight AuthController actions have to answer before the caller holds a token, so they say
        // [AllowAnonymous] (HIS-148). The dangerous way to write that would have been one attribute on
        // the class -- in ASP.NET a class-level [AllowAnonymous] BEATS a method-level [Authorize], so it
        // would silently open /auth/me, the MFA pair, and every passkey and session endpoint here.
        var controller = typeof(Program).Assembly.GetTypes().Single(type => type.Name == "AuthController");

        Assert.Null(controller.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true));

        var open = Actions(controller)
            .Where(action => action.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true) is not null)
            .Select(action => action.Name)
            .OrderBy(name => name)
            .ToList();

        Assert.Equal(
            new[]
            {
                "BeginPasskeyLogin",
                "CompletePasskeyLogin",
                "ForgotPassword",
                "Login",
                "Logout",
                "Refresh",
                "ResetPassword",
                "VerifyMfa",
            },
            open);
    }

    private static bool Declares(MemberInfo member) =>
        member.GetCustomAttribute<AuthorizeAttribute>(inherit: true) is not null ||
        member.GetCustomAttribute<AllowAnonymousAttribute>(inherit: true) is not null;

    /// <summary>The methods MVC would route to: declared on the controller, public, not a property accessor.</summary>
    private static IEnumerable<MethodInfo> Actions(Type controller) =>
        controller.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => !method.IsSpecialName)
            .Where(method => method.GetCustomAttribute<NonActionAttribute>(inherit: true) is null);

    // ---- Harness ------------------------------------------------------------------------------------

    /// <summary>
    /// Reads the real <see cref="AuthorizationOptions"/> our own registration produces. Configuration
    /// is supplied in memory and nothing touches a database.
    /// </summary>
    private static AuthorizationOptions ResolveAuthorizationOptions()
    {
        // AddIdentity reads Jwt and WebAuthn up front and throws if either section is missing, so both
        // are supplied. Nothing here opens a connection: the registration only binds options and adds
        // services.
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "test-issuer",
                ["Jwt:Audience"] = "test-audience",
                ["Jwt:Secret"] = "a-test-signing-secret-long-enough-for-hmac-sha256",
                ["Jwt:AccessTokenMinutes"] = "15",
                ["Jwt:RefreshTokenDays"] = "7",
                ["WebAuthn:ServerDomain"] = "localhost",
                ["WebAuthn:ServerName"] = "GreenLand",
                ["WebAuthn:Origins:0"] = "https://localhost",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddIdentity(configuration, "Development");

        return services.BuildServiceProvider().GetRequiredService<IOptions<AuthorizationOptions>>().Value;
    }

    /// <summary>
    /// A minimal pipeline carrying the same fallback policy, with a stub authentication scheme that
    /// never authenticates anyone. Deliberately not the application's pipeline: booting that would
    /// require its DbContext and make this project's Verify need a database (R-002).
    /// </summary>
    private static async Task<IHost> PipelineAsync(Action<IEndpointRouteBuilder> map)
    {
        var host = await new HostBuilder()
            .ConfigureWebHost(builder =>
            {
                builder.UseTestServer();
                builder.ConfigureServices(services =>
                {
                    services.AddRouting();
                    services.AddAuthentication("Stub").AddScheme<AuthenticationSchemeOptions, StubHandler>("Stub", _ => { });
                    services.AddAuthorization(options =>
                    {
                        options.FallbackPolicy = new AuthorizationPolicyBuilder()
                            .RequireAuthenticatedUser()
                            .Build();
                    });
                });
                builder.Configure(app =>
                {
                    app.UseRouting();
                    app.UseAuthentication();
                    app.UseAuthorization();
                    app.UseEndpoints(endpoints => map(endpoints));
                });
            })
            .StartAsync();

        return host;
    }

    /// <summary>Authenticates nobody, which is what an unauthenticated caller looks like.</summary>
    private sealed class StubHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        Microsoft.Extensions.Logging.ILoggerFactory logger,
        System.Text.Encodings.Web.UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
            Task.FromResult(AuthenticateResult.NoResult());
    }
}
