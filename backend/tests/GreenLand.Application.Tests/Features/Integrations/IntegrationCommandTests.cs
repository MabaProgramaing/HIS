using GreenLand.Application.Features.Integrations;
using GreenLand.Application.Features.Integrations.ApiKeys.Commands.IssueApiKey;
using GreenLand.Application.Features.Integrations.ApiKeys.Commands.RevokeApiKey;
using GreenLand.Application.Features.Integrations.ApiKeys.Commands.RotateApiKey;
using GreenLand.Application.Features.Integrations.ClientApplications.Commands.CreateClientApplication;
using GreenLand.Application.Features.Integrations.ClientApplications.Commands.SetClientApplicationActive;
using GreenLand.Application.Features.Integrations.ClientApplications.Commands.UpdateClientApplication;
using GreenLand.Application.Features.Integrations.ClientApplications.Queries.ListClientApplications;
using GreenLand.Application.Features.Integrations.ClientApplications.Queries.ListGrantableScopes;
using GreenLand.Application.Features.Integrations.ClientApplications.Queries.ListIntegrationAudit;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Integration;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Integrations;

/// <summary>
/// Spec آ§99: client applications, scoped permissions, API keys, rotation, revocation, audit. The rules that
/// matter are the ones that keep a leaked or over-generous key from doing damage, so each is exercised through
/// the real handlers against a real database.
/// </summary>
public class IntegrationCommandTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 9, 21, 12, 0, 0, TimeSpan.Zero);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(Start);
    private readonly FakeCurrentUserService _currentUser = new();

    public IntegrationCommandTests()
    {
        _fixture.DbContext.Permissions.AddRange(
            Permission.Create("billing:sales-invoices:read", "Read sales invoices"),
            Permission.Create("billing:customer-payments:write", "Record customer payments"),
            Permission.Create("billing:journal-entries:approve", "Approve journal entries"),
            Permission.Create("inventory:items:read", "Read inventory items"));
        _fixture.DbContext.SaveChanges();
    }

    public void Dispose() => _fixture.Dispose();

    private CreateClientApplicationCommandHandler CreateHandler() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    private IssueApiKeyCommandHandler IssueHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    private RotateApiKeyCommandHandler RotateHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    private RevokeApiKeyCommandHandler RevokeHandler() => new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

    private async Task<Guid> CreateApplicationAsync(string name = "POS", params string[] scopes)
    {
        var result = await CreateHandler().Handle(
            new CreateClientApplicationCommand(name, null, scopes.Length == 0 ? ["billing:sales-invoices:read"] : scopes),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.FirstError.Message);
        return result.Value;
    }

    private async Task<IssuedApiKeyDto> IssueAsync(Guid applicationId, int? expiresInDays = null)
    {
        var result = await IssueHandler().Handle(new IssueApiKeyCommand(applicationId, "store-1", expiresInDays), CancellationToken.None);

        Assert.True(result.IsSuccess, result.FirstError.Message);
        return result.Value;
    }

    private Task<List<IntegrationAuditEntry>> AuditAsync() =>
        _fixture.DbContext.IntegrationAuditEntries.AsNoTracking().ToListAsync();

    // ------------------------------------------------------------------ client applications

    [Fact]
    public async Task Create_StoresTheApplication_AndAuditsIt()
    {
        var id = await CreateApplicationAsync("POS", "billing:sales-invoices:read", "billing:customer-payments:write");

        var stored = await _fixture.DbContext.ClientApplications.AsNoTracking().SingleAsync(a => a.Id == id);
        Assert.Equal(["billing:customer-payments:write", "billing:sales-invoices:read"], stored.Scopes.ToArray());

        var audit = Assert.Single(await AuditAsync());
        Assert.Equal(IntegrationAuditEvent.ApplicationCreated, audit.Event);
        Assert.Equal("test-user", audit.Actor);
    }

    [Fact]
    public async Task Create_RefusesADuplicateName()
    {
        await CreateApplicationAsync("POS");

        var again = await CreateHandler().Handle(
            new CreateClientApplicationCommand("POS", null, ["billing:sales-invoices:read"]), CancellationToken.None);

        Assert.True(again.IsFailure);
        Assert.Equal("ClientApplication.DuplicateName", again.FirstError.Code);
    }

    [Theory]
    [InlineData("billing:journal-entries:approve")]
    [InlineData("inventory:items:read")]
    [InlineData("integrations:client-applications:manage-keys")]
    public async Task Create_RefusesAScopeAnExternalApplicationMayNotHold(string scope)
    {
        var result = await CreateHandler().Handle(
            new CreateClientApplicationCommand("Bad", null, ["billing:sales-invoices:read", scope]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ClientApplication.ScopeNotGrantable", result.FirstError.Code);
        Assert.Contains(scope, result.FirstError.Message);
        Assert.Empty(_fixture.DbContext.ClientApplications);
    }

    [Fact]
    public async Task Create_RefusesAScopeThatIsNotARealPermission()
    {
        var result = await CreateHandler().Handle(
            new CreateClientApplicationCommand("Typo", null, ["billing:sales-invoces:read"]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ClientApplication.UnknownScope", result.FirstError.Code);
    }

    [Fact]
    public async Task Update_ReplacesScopes_AndRecordsBeforeAndAfter()
    {
        var id = await CreateApplicationAsync("POS", "billing:sales-invoices:read");

        var result = await new UpdateClientApplicationCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock)
            .Handle(new UpdateClientApplicationCommand(id, "now with payments", ["billing:customer-payments:write"]), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var stored = await _fixture.DbContext.ClientApplications.AsNoTracking().SingleAsync();
        Assert.Equal(["billing:customer-payments:write"], stored.Scopes.ToArray());

        var audit = (await AuditAsync()).Single(a => a.Event == IntegrationAuditEvent.ApplicationUpdated);
        Assert.Contains("billing:sales-invoices:read", audit.Detail);
        Assert.Contains("billing:customer-payments:write", audit.Detail);
    }

    [Fact]
    public async Task Update_AppliesTheSameGrantRulesAsCreate()
    {
        var id = await CreateApplicationAsync("POS");

        var result = await new UpdateClientApplicationCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock)
            .Handle(new UpdateClientApplicationCommand(id, null, ["billing:journal-entries:approve"]), CancellationToken.None);

        Assert.True(result.IsFailure);
        var stored = await _fixture.DbContext.ClientApplications.AsNoTracking().SingleAsync();
        Assert.Equal(["billing:sales-invoices:read"], stored.Scopes.ToArray());
    }

    [Fact]
    public async Task Update_OfAnUnknownApplication_IsNotFound()
    {
        var result = await new UpdateClientApplicationCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock)
            .Handle(new UpdateClientApplicationCommand(Guid.NewGuid(), null, ["billing:sales-invoices:read"]), CancellationToken.None);

        Assert.Equal("ClientApplication.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task SetActive_TogglesTheApplication_AndAuditsBothWays()
    {
        var id = await CreateApplicationAsync();
        var handler = new SetClientApplicationActiveCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

        Assert.True((await handler.Handle(new SetClientApplicationActiveCommand(id, false), CancellationToken.None)).IsSuccess);
        Assert.False((await _fixture.DbContext.ClientApplications.AsNoTracking().SingleAsync()).IsActive);

        Assert.True((await handler.Handle(new SetClientApplicationActiveCommand(id, true), CancellationToken.None)).IsSuccess);
        Assert.True((await _fixture.DbContext.ClientApplications.AsNoTracking().SingleAsync()).IsActive);

        var events = (await AuditAsync()).Select(a => a.Event).ToList();
        Assert.Contains(IntegrationAuditEvent.ApplicationDeactivated, events);
        Assert.Contains(IntegrationAuditEvent.ApplicationReactivated, events);
    }

    // ------------------------------------------------------------------ issuing

    [Fact]
    public async Task Issue_ReturnsTheFullKeyOnce_AndStoresOnlyItsHash()
    {
        var appId = await CreateApplicationAsync();

        var issued = await IssueAsync(appId, expiresInDays: 30);

        Assert.StartsWith("glk_", issued.ApiKey);
        Assert.Equal(Start.AddDays(30), issued.ExpiresAt);

        var stored = await _fixture.DbContext.ApiKeys.AsNoTracking().SingleAsync();
        Assert.Equal(issued.KeyPrefix, stored.KeyPrefix);
        Assert.Equal(ApiKeyGenerator.Hash(issued.ApiKey), stored.KeyHash);
        Assert.NotEqual(issued.ApiKey, stored.KeyHash);

        // Nothing persisted, anywhere, contains the secret itself.
        var secret = issued.ApiKey[$"glk_{issued.KeyPrefix}_".Length..];
        Assert.DoesNotContain(secret, string.Join('|', (await AuditAsync()).Select(a => a.Detail)));
        Assert.DoesNotContain(secret, stored.KeyHash);
    }

    [Fact]
    public async Task Issue_ForAnUnknownOrDeactivatedApplication_IsRefused()
    {
        var unknown = await IssueHandler().Handle(new IssueApiKeyCommand(Guid.NewGuid(), null, null), CancellationToken.None);
        Assert.Equal("ClientApplication.NotFound", unknown.FirstError.Code);

        var appId = await CreateApplicationAsync();
        await new SetClientApplicationActiveCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock)
            .Handle(new SetClientApplicationActiveCommand(appId, false), CancellationToken.None);

        var inactive = await IssueHandler().Handle(new IssueApiKeyCommand(appId, null, null), CancellationToken.None);
        Assert.Equal("ClientApplication.Inactive", inactive.FirstError.Code);
    }

    [Fact]
    public async Task Issue_StopsAtTheLiveKeyLimit_ButRevokedKeysDoNotCount()
    {
        var appId = await CreateApplicationAsync();

        for (var i = 0; i < IssueApiKeyCommandHandler.MaxActiveKeys; i++)
            await IssueAsync(appId);

        var beyondLimit = await IssueHandler().Handle(new IssueApiKeyCommand(appId, null, null), CancellationToken.None);
        Assert.Equal("ApiKey.TooManyActive", beyondLimit.FirstError.Code);

        var oneKey = await _fixture.DbContext.ApiKeys.AsNoTracking().FirstAsync();
        await RevokeHandler().Handle(new RevokeApiKeyCommand(appId, oneKey.Id, "no longer needed"), CancellationToken.None);

        Assert.True((await IssueHandler().Handle(new IssueApiKeyCommand(appId, null, null), CancellationToken.None)).IsSuccess);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(3651)]
    public void IssueValidator_RejectsAnOutOfRangeExpiry(int days)
    {
        var validation = new IssueApiKeyCommandValidator().Validate(new IssueApiKeyCommand(Guid.NewGuid(), null, days));

        Assert.False(validation.IsValid);
    }

    // ------------------------------------------------------------------ rotation

    [Fact]
    public async Task Rotate_IssuesAReplacement_AndGivesTheOldKeyAGraceWindow()
    {
        var appId = await CreateApplicationAsync();
        var old = await IssueAsync(appId);

        var result = await RotateHandler().Handle(new RotateApiKeyCommand(appId, old.KeyId, GraceHours: 12), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotEqual(old.ApiKey, result.Value.ApiKey);

        var oldStored = await _fixture.DbContext.ApiKeys.AsNoTracking().SingleAsync(k => k.Id == old.KeyId);
        var newStored = await _fixture.DbContext.ApiKeys.AsNoTracking().SingleAsync(k => k.Id == result.Value.KeyId);

        Assert.Equal(Start.AddHours(12), oldStored.ExpiresAt);
        Assert.True(oldStored.IsUsable(Start.AddHours(11)));
        Assert.False(oldStored.IsUsable(Start.AddHours(13)));
        Assert.Null(newStored.ExpiresAt);
        Assert.Equal("store-1", newStored.Label);
        Assert.Contains(IntegrationAuditEvent.KeyRotated, (await AuditAsync()).Select(a => a.Event));
    }

    [Fact]
    public async Task Rotate_WithNoGrace_EndsTheOldKeyAtOnce()
    {
        var appId = await CreateApplicationAsync();
        var old = await IssueAsync(appId);

        await RotateHandler().Handle(new RotateApiKeyCommand(appId, old.KeyId, GraceHours: 0), CancellationToken.None);

        var oldStored = await _fixture.DbContext.ApiKeys.AsNoTracking().SingleAsync(k => k.Id == old.KeyId);
        Assert.False(oldStored.IsUsable(Start));
    }

    [Fact]
    public async Task Rotate_NeverLengthensAnOldKeyThatExpiresSooner()
    {
        var appId = await CreateApplicationAsync();
        var old = await IssueAsync(appId, expiresInDays: 1);

        await RotateHandler().Handle(new RotateApiKeyCommand(appId, old.KeyId, GraceHours: 168), CancellationToken.None);

        var oldStored = await _fixture.DbContext.ApiKeys.AsNoTracking().SingleAsync(k => k.Id == old.KeyId);
        Assert.Equal(Start.AddDays(1), oldStored.ExpiresAt);
    }

    [Fact]
    public async Task Rotate_RefusesARevokedKey_ANonExistentKey_AndAKeyOfAnotherApplication()
    {
        var appId = await CreateApplicationAsync("A");
        var otherId = await CreateApplicationAsync("B");
        var key = await IssueAsync(appId);

        var wrongApp = await RotateHandler().Handle(new RotateApiKeyCommand(otherId, key.KeyId), CancellationToken.None);
        Assert.Equal("ApiKey.NotFound", wrongApp.FirstError.Code);

        var missing = await RotateHandler().Handle(new RotateApiKeyCommand(appId, Guid.NewGuid()), CancellationToken.None);
        Assert.Equal("ApiKey.NotFound", missing.FirstError.Code);

        await RevokeHandler().Handle(new RevokeApiKeyCommand(appId, key.KeyId, "compromised"), CancellationToken.None);
        var revoked = await RotateHandler().Handle(new RotateApiKeyCommand(appId, key.KeyId), CancellationToken.None);
        Assert.Equal("ApiKey.NotUsable", revoked.FirstError.Code);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(169)]
    public void RotateValidator_BoundsTheGraceWindow(int hours)
    {
        var validation = new RotateApiKeyCommandValidator().Validate(new RotateApiKeyCommand(Guid.NewGuid(), Guid.NewGuid(), hours));

        Assert.False(validation.IsValid);
    }

    // ------------------------------------------------------------------ revocation

    [Fact]
    public async Task Revoke_RecordsWhyWhoAndWhen_AndAuditsIt()
    {
        var appId = await CreateApplicationAsync();
        var key = await IssueAsync(appId);
        _clock.UtcNow = Start.AddHours(3);

        var result = await RevokeHandler().Handle(new RevokeApiKeyCommand(appId, key.KeyId, "  laptop stolen "), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var stored = await _fixture.DbContext.ApiKeys.AsNoTracking().SingleAsync();
        Assert.True(stored.IsRevoked);
        Assert.Equal("laptop stolen", stored.RevokedReason);
        Assert.Equal("test-user", stored.RevokedBy);
        Assert.Equal(Start.AddHours(3), stored.RevokedAt);
        Assert.Contains(IntegrationAuditEvent.KeyRevoked, (await AuditAsync()).Select(a => a.Event));
    }

    [Fact]
    public async Task Revoke_Twice_IsAConflict_AndLeavesTheFirstReasonIntact()
    {
        var appId = await CreateApplicationAsync();
        var key = await IssueAsync(appId);
        await RevokeHandler().Handle(new RevokeApiKeyCommand(appId, key.KeyId, "first"), CancellationToken.None);

        var again = await RevokeHandler().Handle(new RevokeApiKeyCommand(appId, key.KeyId, "second"), CancellationToken.None);

        Assert.Equal("ApiKey.AlreadyRevoked", again.FirstError.Code);
        Assert.Equal("first", (await _fixture.DbContext.ApiKeys.AsNoTracking().SingleAsync()).RevokedReason);
    }

    [Fact]
    public void RevokeValidator_RequiresAReason()
    {
        var validation = new RevokeApiKeyCommandValidator().Validate(new RevokeApiKeyCommand(Guid.NewGuid(), Guid.NewGuid(), " "));

        Assert.False(validation.IsValid);
    }

    // ------------------------------------------------------------------ queries

    [Fact]
    public async Task List_ShowsEachKeysStatus_AndNeverAHashOrASecret()
    {
        var appId = await CreateApplicationAsync();
        var active = await IssueAsync(appId);
        var revoked = await IssueAsync(appId);
        var expiring = await IssueAsync(appId, expiresInDays: 1);
        await RevokeHandler().Handle(new RevokeApiKeyCommand(appId, revoked.KeyId, "done"), CancellationToken.None);
        _clock.UtcNow = Start.AddDays(2);

        var result = await new ListClientApplicationsQueryHandler(_fixture.DbContext, _clock)
            .Handle(new ListClientApplicationsQuery(), CancellationToken.None);

        var keys = Assert.Single(result.Value).Keys.ToDictionary(k => k.Id);
        Assert.Equal("Active", keys[active.KeyId].Status);
        Assert.Equal("Revoked", keys[revoked.KeyId].Status);
        Assert.Equal("Expired", keys[expiring.KeyId].Status);

        var json = System.Text.Json.JsonSerializer.Serialize(result.Value);
        Assert.DoesNotContain("glk_", json);
        Assert.DoesNotContain(ApiKeyGenerator.Hash(active.ApiKey), json);
    }

    [Fact]
    public async Task GrantableScopes_ListsOnlyBillingPermissionsAKeyMayHold()
    {
        var result = await new ListGrantableScopesQueryHandler(_fixture.DbContext)
            .Handle(new ListGrantableScopesQuery(), CancellationToken.None);

        Assert.Equal(
            ["billing:customer-payments:write", "billing:sales-invoices:read"],
            result.Value.Select(s => s.Code).ToArray());
    }

    [Fact]
    public async Task Audit_IsNewestFirst_AndCanBeFilteredToOneApplication()
    {
        var a = await CreateApplicationAsync("A");
        _clock.UtcNow = Start.AddMinutes(1);
        var b = await CreateApplicationAsync("B");
        _clock.UtcNow = Start.AddMinutes(2);
        await IssueAsync(b);

        var all = await new ListIntegrationAuditQueryHandler(_fixture.DbContext)
            .Handle(new ListIntegrationAuditQuery(), CancellationToken.None);
        Assert.Equal(["KeyIssued", "ApplicationCreated", "ApplicationCreated"], all.Value.Select(e => e.Event).ToArray());

        var onlyA = await new ListIntegrationAuditQueryHandler(_fixture.DbContext)
            .Handle(new ListIntegrationAuditQuery(a), CancellationToken.None);
        Assert.Single(onlyA.Value);
    }
}
