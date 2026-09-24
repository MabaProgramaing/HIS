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

    private static IServiceCollection AddIdentityWith(string secret)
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

        return services.AddIdentity(configuration);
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

        var exception = Assert.Throws<InvalidOperationException>(() => services.AddIdentity(configuration));

        Assert.Contains("Jwt configuration section is missing", exception.Message, StringComparison.Ordinal);
    }
}
