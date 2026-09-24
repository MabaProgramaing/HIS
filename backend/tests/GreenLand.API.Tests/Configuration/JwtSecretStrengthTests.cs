using System.Text.Json;
using GreenLand.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace GreenLand.API.Tests.Configuration;

/// <summary>
/// A deployment cannot start with a signing key too short to be worth signing with (HIS-185).
///
/// <para>
/// <b>What was already enforced, and what was not.</b> Presence was checked twice — the null check on the
/// bound section, and <c>JwtSettings</c> declaring <c>Issuer</c>, <c>Audience</c> and <c>Secret</c> as
/// <c>required</c>, so the binder refuses a present-but-incomplete section. Nothing checked <b>length</b>:
/// a six-character secret started the application normally.
/// </para>
///
/// <para>
/// <b>Why the tests live in this project.</b> The check is in <c>GreenLand.Identity.AddIdentity</c>, and
/// <c>GreenLand.Application.Tests</c> does not reference that project — only this one reaches it, through
/// <c>GreenLand.API</c>. The task's Verify filter runs the Application tests, so it does not see these; the
/// LOG says so and reports both runs.
/// </para>
///
/// <para>
/// <b>And they go through <c>AddIdentity</c> itself</b>, not a helper, so what is covered is the wiring a
/// deployment actually executes. A guard that existed but was never called would pass a helper test.
/// </para>
/// </summary>
public class JwtSecretStrengthTests
{
    private const string LongEnoughSecret = "0123456789012345678901234567890123456789";

    private static IServiceCollection AddIdentityWith(string secret, string environmentName = "Development")
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "greenland-his",
                ["Jwt:Audience"] = "greenland-his-clients",
                ["Jwt:Secret"] = secret,
                ["WebAuthn:ServerDomain"] = "localhost",
                ["WebAuthn:ServerName"] = "GreenLand HIS (Test)",
                ["WebAuthn:Origins:0"] = "http://localhost:8080",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();

        return services.AddIdentity(configuration, environmentName);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("0123456789")]
    [InlineData("0123456789012345678901234567890")] // 31 -- one short of the minimum, the case an off-by-one breaks
    public void ASecretShorterThanTheMinimum_RefusesStartup_WithAMessageNamingTheMinimum(string secret)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => AddIdentityWith(secret));

        // THE MESSAGE IS ASSERTED, NOT ONLY THE THROW. Both sibling products name their number for the same
        // reason: a deployer who reads "Jwt:Secret must be set" has to go and find out what "set" means,
        // and one who reads "at least 32 characters" does not.
        Assert.Contains("Jwt:Secret", exception.Message, StringComparison.Ordinal);
        Assert.Contains("32", exception.Message, StringComparison.Ordinal);
        Assert.Contains(secret.Length.ToString(), exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("01234567890123456789012345678901")] // exactly 32 -- the boundary is allowed, not refused
    [InlineData(LongEnoughSecret)]
    [InlineData("dev-only-local-secret-key-do-not-use-in-production-32chars-min")]
    public void ASecretAtOrAboveTheMinimum_StartsNormally(string secret)
    {
        var services = AddIdentityWith(secret);

        Assert.NotEmpty(services);

        // The third case is the secret appsettings.Development.json actually ships (62 characters), so this
        // also pins that local development is undisturbed by the new check -- which is the half of a
        // startup guard that is easy to forget and expensive to get wrong.
        Assert.True(secret.Length >= DependencyInjection.MinimumJwtSecretLength);
    }

    [Fact]
    public void TheMissingSectionStillFailsFirst_SoThisDidNotReplaceThePresenceCheck()
    {
        // The new rule is an addition. A configuration with no Jwt section at all must still fail on the
        // section, with the message that names it, rather than on a length it cannot have.
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();

        // Production, so the HIS-195 branch is armed too: the ordering claim is only worth testing where
        // every later rule would also have something to say.
        var exception = Assert.Throws<InvalidOperationException>(() => services.AddIdentity(configuration, "Production"));

        Assert.Contains("Jwt configuration section is missing", exception.Message, StringComparison.Ordinal);
    }
}

/// <summary>
/// Production will not start on the signing secret this repository ships (HIS-195).
///
/// <para>
/// <b>What this closes.</b> <c>appsettings.Development.json:7</c> has carried
/// <c>"dev-only-local-secret-key-do-not-use-in-production-32chars-min"</c> since <c>191e476c</c>
/// (2026-08-23). It is 62 characters, so HIS-185's length rule is perfectly happy with it. Anybody who can
/// read this repository can mint a token a deployment running on it would accept.
/// </para>
///
/// <para>
/// <b>Why "it only loads in Development" was not enough.</b> That holds exactly as long as nobody deploys
/// with <c>ASPNETCORE_ENVIRONMENT=Development</c>, or hands the value over by any other route -- an
/// environment variable copied between deployments, a secret store seeded from the repo. Both sibling
/// products guard the default key itself rather than the file it lives in, for that reason.
/// </para>
/// </summary>
public class JwtSecretDevelopmentValueTests
{
    private const string DevelopmentSecret = "dev-only-local-secret-key-do-not-use-in-production-32chars-min";

    private static IServiceCollection AddIdentityWith(string secret, string environmentName)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "greenland-his",
                ["Jwt:Audience"] = "greenland-his-clients",
                ["Jwt:Secret"] = secret,
                ["WebAuthn:ServerDomain"] = "localhost",
                ["WebAuthn:ServerName"] = "GreenLand HIS (Test)",
                ["WebAuthn:Origins:0"] = "http://localhost:8080",
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();

        return services.AddIdentity(configuration, environmentName);
    }

    [Fact]
    public void StartingInProductionOnTheCommittedDevelopmentSecret_Throws_WithAMessageNamingTheSetting()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => AddIdentityWith(DevelopmentSecret, "Production"));

        // The setting is named because a deployer reading "the secret is wrong" has to go and find out
        // which one; HIS-185 established that and this follows it.
        Assert.Contains("Jwt:Secret", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Production", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("  dev-only-local-secret-key-do-not-use-in-production-32chars-min  ")]
    [InlineData("DEV-ONLY-LOCAL-SECRET-KEY-DO-NOT-USE-IN-PRODUCTION-32CHARS-MIN")]
    [InlineData("dev-only-local-secret-key-do-not-use-in-production-32chars-min\n")]
    public void ANearMissCopyOfTheDevelopmentSecret_IsStillRefused(string secret)
    {
        // The comparison is trimmed and case-insensitive on purpose. A trailing newline from a shell
        // here-doc, or a value that went through something that upper-cased it, is the realistic way this
        // string gets moved between deployments -- and exact equality would wave all three through.
        Assert.Throws<InvalidOperationException>(() => AddIdentityWith(secret, "Production"));
    }

    [Fact]
    public void ADeploymentSecretOfItsOwn_StartsInProduction()
    {
        var services = AddIdentityWith("a-secret-generated-for-this-deployment-only", "Production");

        Assert.NotEmpty(services);
    }

    [Fact]
    public void TheSameSecretInDevelopment_StartsNormally()
    {
        // The half that is easy to forget: the guard must not break a plain local run, which is the entire
        // reason the value is in appsettings.Development.json and why deleting it was out of scope.
        var services = AddIdentityWith(DevelopmentSecret, "Development");

        Assert.NotEmpty(services);
    }

    [Fact]
    public void AShortSecretInProduction_StillFailsOnItsLength()
    {
        // Ordering, the other way round from the missing-section case: a six-character secret is wrong in
        // every environment, and HIS-185's message is the more useful one when both rules could fire.
        var exception = Assert.Throws<InvalidOperationException>(() => AddIdentityWith("short", "Production"));

        Assert.Contains("at least 32 characters", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheConstantBesideTheGuard_IsTheSecretTheRepositoryActuallyShips()
    {
        // The duplication this task had to settle. Keeping the known value beside the guard is right --
        // GreenLand.Identity has no business reading the API project's configuration at startup -- but it
        // leaves a constant and a JSON file that must stay equal with nothing in the application enforcing
        // it. This is that enforcement: change one without the other and the build says so, naming both.
        var appsettings = Path.Combine(
            RepositoryRoot(), "backend", "src", "Presentation", "GreenLand.API", "appsettings.Development.json");

        using var document = JsonDocument.Parse(File.ReadAllText(appsettings));
        var shipped = document.RootElement.GetProperty("Jwt").GetProperty("Secret").GetString();

        Assert.Equal(DependencyInjection.KnownDevelopmentSecret, shipped);
        Assert.Equal(DevelopmentSecret, shipped);
    }

    /// <summary>Walks up from the test assembly, the way <c>PharmacyPlanCoverageTests</c> does.</summary>
    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CHANGELOG.md")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("CHANGELOG.md not found above " + AppContext.BaseDirectory);
    }
}
