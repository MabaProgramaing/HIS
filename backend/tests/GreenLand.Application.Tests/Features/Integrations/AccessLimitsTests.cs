using GreenLand.Application.Features.Integrations;
using GreenLand.Application.Features.Integrations.ApiKeys.Commands.IssueApiKey;
using GreenLand.Application.Features.Integrations.ClientApplications.Commands.CreateClientApplication;
using GreenLand.Application.Features.Integrations.ClientApplications.Commands.SetClientApplicationAccessLimits;
using GreenLand.Application.Features.Integrations.ClientApplications.Queries.ListClientApplications;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Integration;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Tests.Features.Integrations;

/// <summary>
/// A stolen key is only as useful as where it can be used from and how fast. The address check is made at the door, before
/// any request runs, is audited like any other rejected key, and answers the caller with the same uniform "invalid key".
/// </summary>
public class AccessLimitsTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 9, 21, 12, 0, 0, TimeSpan.Zero);

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(Start);
    private readonly FakeCurrentUserService _user = new();
    private Guid _applicationId;

    public AccessLimitsTests()
    {
        _fixture.DbContext.Permissions.Add(Permission.Create("billing:sales-invoices:read", "Read sales invoices"));
        _fixture.DbContext.SaveChanges();
    }

    public void Dispose() => _fixture.Dispose();

    private async Task<string> SetUpKeyAsync()
    {
        _applicationId = (await new CreateClientApplicationCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _user, _clock)
            .Handle(new CreateClientApplicationCommand("POS", null, ["billing:sales-invoices:read"]), CancellationToken.None)).Value;

        return (await new IssueApiKeyCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _user, _clock)
            .Handle(new IssueApiKeyCommand(_applicationId, null, null), CancellationToken.None)).Value.ApiKey;
    }

    private SetClientApplicationAccessLimitsCommandHandler Handler() => new(_fixture.DbContext, _fixture.UnitOfWork, _user, _clock);

    private Task<ApiKeyAuthenticationResult> AuthenticateAsync(string key, string? ip) =>
        new ApiKeyAuthenticator(_fixture.DbContext, _clock).AuthenticateAsync(key, ip, CancellationToken.None);

    private Task<List<IntegrationAuditEntry>> FailuresAsync() =>
        _fixture.DbContext.IntegrationAuditEntries.AsNoTracking().Where(e => e.Event == IntegrationAuditEvent.AuthenticationFailed).ToListAsync();

    [Fact]
    public async Task WithNoAllowList_TheKeyWorksFromAnywhere()
    {
        var key = await SetUpKeyAsync();

        Assert.True((await AuthenticateAsync(key, "198.51.100.9")).Succeeded);
        Assert.True((await AuthenticateAsync(key, null)).Succeeded);
    }

    [Fact]
    public async Task WithAnAllowList_TheKeyWorksOnlyFromThoseAddresses()
    {
        var key = await SetUpKeyAsync();
        await Handler().Handle(new SetClientApplicationAccessLimitsCommand(_applicationId, ["203.0.113.0/24"], null), CancellationToken.None);

        Assert.True((await AuthenticateAsync(key, "203.0.113.50")).Succeeded);
        Assert.False((await AuthenticateAsync(key, "198.51.100.9")).Succeeded);
        Assert.False((await AuthenticateAsync(key, null)).Succeeded);
    }

    [Fact]
    public async Task ARejectionByAddress_IsAudited_WithTheSourceAndTheReason_AndTheKeyStaysValid()
    {
        var key = await SetUpKeyAsync();
        await Handler().Handle(new SetClientApplicationAccessLimitsCommand(_applicationId, ["203.0.113.0/24"], null), CancellationToken.None);

        await AuthenticateAsync(key, "198.51.100.9");

        var failure = Assert.Single(await FailuresAsync());
        Assert.Contains("source address not allowed", failure.Detail);
        Assert.Equal("198.51.100.9", failure.IpAddress);
        Assert.True((await AuthenticateAsync(key, "203.0.113.1")).Succeeded);
    }

    [Fact]
    public async Task RemovingTheAllowList_LiftsTheRestrictionAtOnce()
    {
        var key = await SetUpKeyAsync();
        await Handler().Handle(new SetClientApplicationAccessLimitsCommand(_applicationId, ["203.0.113.0/24"], null), CancellationToken.None);
        Assert.False((await AuthenticateAsync(key, "198.51.100.9")).Succeeded);

        await Handler().Handle(new SetClientApplicationAccessLimitsCommand(_applicationId, [], null), CancellationToken.None);

        Assert.True((await AuthenticateAsync(key, "198.51.100.9")).Succeeded);
    }

    [Fact]
    public async Task TheRateLimit_TravelsWithTheAuthenticatedResult()
    {
        var key = await SetUpKeyAsync();
        Assert.Null((await AuthenticateAsync(key, "1.1.1.1")).RateLimitPerMinute);

        await Handler().Handle(new SetClientApplicationAccessLimitsCommand(_applicationId, [], 90), CancellationToken.None);

        Assert.Equal(90, (await AuthenticateAsync(key, "1.1.1.1")).RateLimitPerMinute);
    }

    [Fact]
    public async Task TheCommand_StoresNormalisedRanges_AndAuditsBeforeAndAfter()
    {
        await SetUpKeyAsync();

        var result = await Handler().Handle(
            new SetClientApplicationAccessLimitsCommand(_applicationId, ["203.0.113.77/24", "198.51.100.7"], 200), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var stored = await _fixture.DbContext.ClientApplications.AsNoTracking().SingleAsync();
        Assert.Equal(["198.51.100.7/32", "203.0.113.0/24"], stored.AllowedIpRanges.ToArray());
        Assert.Equal(200, stored.RateLimitPerMinute);

        var audit = (await _fixture.DbContext.IntegrationAuditEntries.AsNoTracking().ToListAsync())
            .Single(a => a.Event == IntegrationAuditEvent.ApplicationUpdated);
        Assert.Contains("anywhere", audit.Detail);
        Assert.Contains("203.0.113.0/24", audit.Detail);
        Assert.Contains("200/min", audit.Detail);
    }

    [Fact]
    public async Task InvalidLimits_AreRefused_AndAnUnknownApplicationIsNotFound()
    {
        await SetUpKeyAsync();

        var bad = await Handler().Handle(new SetClientApplicationAccessLimitsCommand(_applicationId, ["nonsense"], null), CancellationToken.None);
        Assert.Equal("ClientApplication.InvalidAccessLimits", bad.FirstError.Code);

        var missing = await Handler().Handle(new SetClientApplicationAccessLimitsCommand(Guid.NewGuid(), [], null), CancellationToken.None);
        Assert.Equal("ClientApplication.NotFound", missing.FirstError.Code);

        var validator = new SetClientApplicationAccessLimitsCommandValidator();
        Assert.False(validator.Validate(new SetClientApplicationAccessLimitsCommand(Guid.NewGuid(), ["nonsense"], null)).IsValid);
        Assert.False(validator.Validate(new SetClientApplicationAccessLimitsCommand(Guid.NewGuid(), [], 0)).IsValid);
        Assert.False(validator.Validate(new SetClientApplicationAccessLimitsCommand(Guid.NewGuid(), [], ClientApplication.MaxRateLimitPerMinute + 1)).IsValid);
        Assert.True(validator.Validate(new SetClientApplicationAccessLimitsCommand(Guid.NewGuid(), ["10.0.0.0/8"], 100)).IsValid);
    }

    [Fact]
    public async Task TheList_ShowsTheLimitsOfEachApplication()
    {
        await SetUpKeyAsync();
        await Handler().Handle(new SetClientApplicationAccessLimitsCommand(_applicationId, ["203.0.113.0/24"], 75), CancellationToken.None);

        var list = await new ListClientApplicationsQueryHandler(_fixture.DbContext, _clock).Handle(new ListClientApplicationsQuery(), CancellationToken.None);

        var app = Assert.Single(list.Value);
        Assert.Equal(["203.0.113.0/24"], app.AllowedIpRanges.ToArray());
        Assert.Equal(75, app.RateLimitPerMinute);
    }
}
