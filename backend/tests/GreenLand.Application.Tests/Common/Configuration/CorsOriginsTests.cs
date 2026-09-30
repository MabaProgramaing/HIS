using GreenLand.Application.Common.Configuration;

namespace GreenLand.Application.Tests.Common.Configuration;

/// <summary>
/// Which origins the API answers cross-origin requests from (HIS-204).
///
/// <para>
/// <b>The defect.</b> <c>Program.cs</c> read
/// <c>GetSection("Cors:AllowedOrigins").Get&lt;string[]&gt;() ?? ["http://localhost:4200"]</c>, and the key
/// was defined in no <c>appsettings</c> file, no <c>docker-compose.yml</c> and no workflow. The fallback
/// was therefore not a development convenience — <b>it was the production policy</b>, and the single
/// origin production trusted was a developer's Angular dev server.
/// </para>
///
/// <para>
/// <b>Sized as a tidy-up, deliberately.</b> Production serves the app and the API from one origin, which
/// is what the cookie- and BroadcastChannel-based SSO needs, so the default policy never engages today.
/// These tests pin the decision; they do not claim a live breach was closed.
/// </para>
/// </summary>
public class CorsOriginsTests
{
    [Fact]
    public void AProductionHostWithNothingConfigured_DoesNotReceiveTheLocalhostPolicy()
    {
        // The assertion the defect would have failed.
        var origins = CorsOrigins.Resolve(null, isDevelopment: false);

        Assert.Empty(origins);
        Assert.DoesNotContain(CorsOrigins.DevelopmentOrigin, origins);
    }

    [Fact]
    public void ADevelopmentHostWithNothingConfigured_StillReachesTheAngularDevServer()
    {
        // The half that is easy to break and expensive to get wrong: a local run with no key must still
        // work exactly as it did.
        var origins = CorsOrigins.Resolve(null, isDevelopment: true);

        Assert.Equal([CorsOrigins.DevelopmentOrigin], origins);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AConfiguredListAlwaysWins(bool isDevelopment)
    {
        // Including in Development: a developer who sets the key means it. ui-walk.mjs relies on exactly
        // this, setting Cors__AllowedOrigins__0 to http://localhost:4205 for its runs.
        var origins = CorsOrigins.Resolve(["https://his.example.test"], isDevelopment);

        Assert.Equal(["https://his.example.test"], origins);
    }

    [Fact]
    public void AnEmptyConfiguredList_IsTreatedAsNothingConfigured()
    {
        // This is what appsettings.json now ships, so it decides what a default production host does.
        Assert.Empty(CorsOrigins.Resolve([], isDevelopment: false));
        Assert.Equal([CorsOrigins.DevelopmentOrigin], CorsOrigins.Resolve([], isDevelopment: true));
    }

    [Fact]
    public void BlankEntriesAreIgnoredRatherThanTrusted()
    {
        // An origin of "" would otherwise be handed to WithOrigins, and a blank entry left behind by an
        // environment-variable override is the realistic way one appears.
        Assert.Empty(CorsOrigins.Resolve(["", "   "], isDevelopment: false));
        Assert.Equal(["https://his.example.test"], CorsOrigins.Resolve(["", "https://his.example.test"], isDevelopment: false));
    }

    [Fact]
    public void SurroundingWhitespaceIsTrimmed()
    {
        // A trailing space in a deployment variable is a mismatch the browser reports as a CORS failure
        // with no explanation of why.
        Assert.Equal(["https://his.example.test"], CorsOrigins.Resolve([" https://his.example.test "], isDevelopment: false));
    }

    [Fact]
    public void TheDevelopmentFallbackIsTheAngularDevServerAndNothingElse()
    {
        // Pinned so it cannot quietly grow into a list of conveniences that a Development deployment
        // would then trust.
        Assert.Equal("http://localhost:4200", CorsOrigins.DevelopmentOrigin);
        Assert.Single(CorsOrigins.Resolve(null, isDevelopment: true));
    }
}
