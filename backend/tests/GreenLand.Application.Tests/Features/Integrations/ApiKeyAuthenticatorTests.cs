using GreenLand.Application.Features.Integrations;
using GreenLand.Application.Features.Integrations.ApiKeys.Commands.IssueApiKey;
using GreenLand.Application.Features.Integrations.ApiKeys.Commands.RevokeApiKey;
using GreenLand.Application.Features.Integrations.ApiKeys.Commands.RotateApiKey;
using GreenLand.Application.Features.Integrations.ClientApplications.Commands.CreateClientApplication;
using GreenLand.Application.Features.Integrations.ClientApplications.Commands.SetClientApplicationActive;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Integration;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Integrations;

/// <summary>
/// The decision at the door: is this key good, and what may its holder do. Driven through the real commands
/// (so the keys are issued, rotated and revoked the way they are in production) against a controllable clock.
/// </summary>
public class ApiKeyAuthenticatorTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 9, 21, 12, 0, 0, TimeSpan.Zero);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(Start);
    private readonly FakeCurrentUserService _currentUser = new();
    private Guid _applicationId;

    public ApiKeyAuthenticatorTests()
    {
        _fixture.DbContext.Permissions.AddRange(
            Permission.Create("billing:sales-invoices:read", "Read sales invoices"),
            Permission.Create("billing:customer-payments:write", "Record customer payments"));
        _fixture.DbContext.SaveChanges();
    }

    public void Dispose() => _fixture.Dispose();

    private ApiKeyAuthenticator Authenticator() => new(_fixture.DbContext, _clock);

    private async Task<IssuedApiKeyDto> SetUpAsync(int? expiresInDays = null)
    {
        var created = await new CreateClientApplicationCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock)
            .Handle(new CreateClientApplicationCommand(
                "POS", null, ["billing:sales-invoices:read", "billing:customer-payments:write"]), CancellationToken.None);

        _applicationId = created.Value;

        return (await new IssueApiKeyCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock)
            .Handle(new IssueApiKeyCommand(_applicationId, "store-1", expiresInDays), CancellationToken.None)).Value;
    }

    private Task<List<IntegrationAuditEntry>> FailuresAsync() =>
        _fixture.DbContext.IntegrationAuditEntries.AsNoTracking()
            .Where(e => e.Event == IntegrationAuditEvent.AuthenticationFailed).ToListAsync();

    [Fact]
    public async Task AValidKey_Succeeds_AndCarriesTheApplicationsScopes()
    {
        var key = await SetUpAsync();

        var result = await Authenticator().AuthenticateAsync(key.ApiKey, "10.0.0.1", CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(_applicationId, result.ClientApplicationId);
        Assert.Equal("POS", result.ApplicationName);
        Assert.Equal(["billing:customer-payments:write", "billing:sales-invoices:read"], result.Scopes.ToArray());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Bearer abc")]
    [InlineData("glk_0123456789ab_unknownsecret")]
    public async Task AKeyThatIsMissingMalformedOrUnknown_Fails_WithoutAnAuditEntry(string? presented)
    {
        await SetUpAsync();

        var result = await Authenticator().AuthenticateAsync(presented, null, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Empty(await FailuresAsync());
    }

    [Fact]
    public async Task TheRightPrefixWithTheWrongSecret_Fails_AndIsAudited()
    {
        var key = await SetUpAsync();
        var forged = $"glk_{key.KeyPrefix}_{new string('x', 43)}";

        var result = await Authenticator().AuthenticateAsync(forged, "203.0.113.9", CancellationToken.None);

        Assert.False(result.Succeeded);
        var failure = Assert.Single(await FailuresAsync());
        Assert.Contains("wrong secret", failure.Detail);
        Assert.Equal("203.0.113.9", failure.IpAddress);
        Assert.DoesNotContain(new string('x', 43), failure.Detail);
    }

    [Fact]
    public async Task GuessingRepeatedly_LeavesOneAuditEntryPerMinute_NotAFlood()
    {
        var key = await SetUpAsync();
        var forged = $"glk_{key.KeyPrefix}_{new string('y', 43)}";

        for (var i = 0; i < 25; i++)
            await Authenticator().AuthenticateAsync(forged, null, CancellationToken.None);

        Assert.Single(await FailuresAsync());

        _clock.UtcNow = Start.Add(ApiKeyAuthenticator.FailureAuditInterval).AddSeconds(1);
        await Authenticator().AuthenticateAsync(forged, null, CancellationToken.None);

        Assert.Equal(2, (await FailuresAsync()).Count);
    }

    [Fact]
    public async Task ARevokedKey_Fails_AndSaysSoInTheAudit()
    {
        var key = await SetUpAsync();
        await new RevokeApiKeyCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock)
            .Handle(new RevokeApiKeyCommand(_applicationId, key.KeyId, "compromised"), CancellationToken.None);

        var result = await Authenticator().AuthenticateAsync(key.ApiKey, null, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Contains("revoked", Assert.Single(await FailuresAsync()).Detail);
    }

    [Fact]
    public async Task AnExpiredKey_Fails_ExactlyAtItsExpiry()
    {
        var key = await SetUpAsync(expiresInDays: 30);

        _clock.UtcNow = Start.AddDays(30).AddSeconds(-1);
        Assert.True((await Authenticator().AuthenticateAsync(key.ApiKey, null, CancellationToken.None)).Succeeded);

        _clock.UtcNow = Start.AddDays(30);
        var expired = await Authenticator().AuthenticateAsync(key.ApiKey, null, CancellationToken.None);

        Assert.False(expired.Succeeded);
        Assert.Contains("expired", Assert.Single(await FailuresAsync()).Detail);
    }

    [Fact]
    public async Task DeactivatingTheApplication_StopsItsKeys_AndReactivatingRestoresThem()
    {
        var key = await SetUpAsync();
        var setActive = new SetClientApplicationActiveCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

        await setActive.Handle(new SetClientApplicationActiveCommand(_applicationId, false), CancellationToken.None);
        var stopped = await Authenticator().AuthenticateAsync(key.ApiKey, null, CancellationToken.None);
        Assert.False(stopped.Succeeded);
        Assert.Contains("deactivated", Assert.Single(await FailuresAsync()).Detail);

        await setActive.Handle(new SetClientApplicationActiveCommand(_applicationId, true), CancellationToken.None);
        Assert.True((await Authenticator().AuthenticateAsync(key.ApiKey, null, CancellationToken.None)).Succeeded);
    }

    /// <summary>The whole point of rotation: both keys work during the window, only the new one after it.</summary>
    [Fact]
    public async Task DuringARotationGraceWindow_BothKeysWork_AfterItOnlyTheNewOne()
    {
        var old = await SetUpAsync();
        var rotated = (await new RotateApiKeyCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock)
            .Handle(new RotateApiKeyCommand(_applicationId, old.KeyId, GraceHours: 24), CancellationToken.None)).Value;

        _clock.UtcNow = Start.AddHours(23);
        Assert.True((await Authenticator().AuthenticateAsync(old.ApiKey, null, CancellationToken.None)).Succeeded);
        Assert.True((await Authenticator().AuthenticateAsync(rotated.ApiKey, null, CancellationToken.None)).Succeeded);

        _clock.UtcNow = Start.AddHours(25);
        Assert.False((await Authenticator().AuthenticateAsync(old.ApiKey, null, CancellationToken.None)).Succeeded);
        Assert.True((await Authenticator().AuthenticateAsync(rotated.ApiKey, null, CancellationToken.None)).Succeeded);
    }

    /// <summary>A scope written straight into the database must still not carry a person-only permission.</summary>
    [Fact]
    public async Task AScopeThatIsNoLongerGrantable_IsDroppedEvenIfStoredOnTheApplication()
    {
        var key = await SetUpAsync();
        var application = await _fixture.DbContext.ClientApplications.SingleAsync();
        application.Update(null, ["billing:sales-invoices:read", "billing:journal-entries:approve", "inventory:items:read"]);
        await _fixture.DbContext.SaveChangesAsync();

        var result = await Authenticator().AuthenticateAsync(key.ApiKey, null, CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(["billing:sales-invoices:read"], result.Scopes.ToArray());
    }

    [Fact]
    public async Task LastUsedAt_IsRecorded_ButOnlyOncePerInterval()
    {
        var key = await SetUpAsync();
        var authenticator = Authenticator();

        await authenticator.AuthenticateAsync(key.ApiKey, null, CancellationToken.None);
        Assert.Equal(Start, (await _fixture.DbContext.ApiKeys.AsNoTracking().SingleAsync()).LastUsedAt);

        _clock.UtcNow = Start.AddSeconds(30);
        await authenticator.AuthenticateAsync(key.ApiKey, null, CancellationToken.None);
        Assert.Equal(Start, (await _fixture.DbContext.ApiKeys.AsNoTracking().SingleAsync()).LastUsedAt);

        _clock.UtcNow = Start.Add(ApiKeyAuthenticator.UseRecordingInterval).AddSeconds(1);
        await authenticator.AuthenticateAsync(key.ApiKey, null, CancellationToken.None);
        Assert.Equal(_clock.UtcNow, (await _fixture.DbContext.ApiKeys.AsNoTracking().SingleAsync()).LastUsedAt);
    }
}
