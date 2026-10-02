using GreenLand.Application.Features.Integrations;
using GreenLand.Application.Features.Integrations.ClientApplications.Commands.CreateClientApplication;
using GreenLand.Application.Features.Integrations.ClientApplications.Commands.SetClientApplicationActive;
using GreenLand.Application.Features.Integrations.Webhooks;
using GreenLand.Application.Features.Integrations.Webhooks.Commands.CreateWebhookSubscription;
using GreenLand.Application.Features.Integrations.Webhooks.Commands.RequeueWebhookDelivery;
using GreenLand.Application.Features.Integrations.Webhooks.Commands.RotateWebhookSecret;
using GreenLand.Application.Features.Integrations.Webhooks.Commands.SendTestWebhook;
using GreenLand.Application.Features.Integrations.Webhooks.Commands.SetWebhookSubscriptionActive;
using GreenLand.Application.Features.Integrations.Webhooks.Commands.UpdateWebhookSubscription;
using GreenLand.Application.Features.Integrations.Webhooks.Queries.ListWebhookDeliveries;
using GreenLand.Application.Features.Integrations.Webhooks.Queries.ListWebhookEventTypes;
using GreenLand.Application.Features.Integrations.Webhooks.Queries.ListWebhookSubscriptions;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Integration;
using GreenLand.Domain.Entities.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Integrations;

/// <summary>
/// Spec §98: an external system is told about Billing events. What matters is who may be told what (only what
/// their scopes let them read), where (never an internal address), and that the secret that proves the sender is
/// shown once and stored nowhere.
/// </summary>
public class WebhookCommandTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 9, 21, 12, 0, 0, TimeSpan.Zero);
    private const string GoodUrl = "https://hooks.example.com/greenland";

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(Start);
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly WebhookOptions _options = new() { SigningKey = "0123456789abcdef0123456789abcdef-server-key" };
    private Guid _applicationId;

    public WebhookCommandTests()
    {
        _fixture.DbContext.Permissions.AddRange(
            Permission.Create("billing:sales-invoices:read", "Read sales invoices"),
            Permission.Create("billing:customer-payments:read", "Read customer payments"),
            Permission.Create("billing:purchase-invoices:read", "Read purchase invoices"));
        _fixture.DbContext.SaveChanges();

        _applicationId = CreateApplication("POS", "billing:sales-invoices:read", "billing:customer-payments:read");
    }

    public void Dispose() => _fixture.Dispose();

    private WebhookSigner Signer() => new(Options.Create(_options));

    private Guid CreateApplication(string name, params string[] scopes)
    {
        var result = new CreateClientApplicationCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock)
            .Handle(new CreateClientApplicationCommand(name, null, scopes), CancellationToken.None).GetAwaiter().GetResult();

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        return result.Value;
    }

    private CreateWebhookSubscriptionCommandHandler CreateHandler() =>
        new(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock, Signer(), Options.Create(_options));

    private async Task<CreatedWebhookDto> CreateAsync(string url = GoodUrl, params string[] events)
    {
        var result = await CreateHandler().Handle(
            new CreateWebhookSubscriptionCommand(_applicationId, url, null, events.Length == 0 ? [WebhookEventTypes.SalesInvoicePosted] : events),
            CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        return result.Value;
    }

    private Task<List<IntegrationAuditEntry>> AuditAsync() => _fixture.DbContext.IntegrationAuditEntries.AsNoTracking().ToListAsync();

    // ------------------------------------------------------------------ create

    [Fact]
    public async Task Create_SavesTheWebhook_ReturnsTheSecretOnce_AndStoresNoSecret()
    {
        var created = await CreateAsync(events: [WebhookEventTypes.SalesInvoicePosted, WebhookEventTypes.CustomerPaymentReceived]);

        var stored = await _fixture.DbContext.WebhookSubscriptions.AsNoTracking().SingleAsync();
        Assert.Equal(GoodUrl, stored.Url);
        Assert.Equal(1, stored.SecretVersion);
        Assert.Equal(Signer().DeriveSecret(stored.Id, 1), created.SigningSecret);

        // The secret is derived on demand: there is nothing in any column, or in the audit text, to recover it from.
        var everything = string.Join('|', stored.Url, stored.EventTypeList, stored.Description, string.Join('|', (await AuditAsync()).Select(a => a.Detail)));
        Assert.DoesNotContain(created.SigningSecret, everything);
        Assert.DoesNotContain(created.SigningSecret[WebhookSigner.SecretPrefix.Length..], everything);

        Assert.Equal(IntegrationAuditEvent.WebhookCreated, (await AuditAsync()).Single(a => a.Event == IntegrationAuditEvent.WebhookCreated).Event);
    }

    /// <summary>A webhook must not be a side door around the scopes that limit the API.</summary>
    [Fact]
    public async Task Create_RefusesAnEventTheApplicationCouldNotHaveReadItself()
    {
        var result = await CreateHandler().Handle(
            new CreateWebhookSubscriptionCommand(_applicationId, GoodUrl, null, [WebhookEventTypes.PurchaseInvoicePosted]), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Webhook.ScopeMissing", result.FirstError.Code);
        Assert.Contains("billing:purchase-invoices:read", result.FirstError.Message);
        Assert.Empty(_fixture.DbContext.WebhookSubscriptions);
    }

    [Theory]
    [InlineData("billing.nope")]
    [InlineData("webhook.ping")]
    [InlineData("hr.employee.created")]
    public async Task Create_RefusesAnEventThatCannotBeSubscribedTo(string eventType)
    {
        var result = await CreateHandler().Handle(
            new CreateWebhookSubscriptionCommand(_applicationId, GoodUrl, null, [eventType]), CancellationToken.None);

        Assert.Equal("Webhook.UnknownEvent", result.FirstError.Code);
    }

    [Theory]
    [InlineData("http://hooks.example.com/x")]
    [InlineData("https://169.254.169.254/latest")]
    [InlineData("https://localhost/x")]
    [InlineData("nonsense")]
    public async Task Create_RefusesAnUnsafeUrl(string url)
    {
        var result = await CreateHandler().Handle(
            new CreateWebhookSubscriptionCommand(_applicationId, url, null, [WebhookEventTypes.SalesInvoicePosted]), CancellationToken.None);

        Assert.Equal("Webhook.InvalidUrl", result.FirstError.Code);
        Assert.Empty(_fixture.DbContext.WebhookSubscriptions);
    }

    [Fact]
    public async Task Create_WithoutAServerSigningKey_SaysWebhooksAreOff()
    {
        _options.SigningKey = null;

        var result = await CreateHandler().Handle(
            new CreateWebhookSubscriptionCommand(_applicationId, GoodUrl, null, [WebhookEventTypes.SalesInvoicePosted]), CancellationToken.None);

        Assert.Equal("Webhook.NotConfigured", result.FirstError.Code);
        Assert.Empty(_fixture.DbContext.WebhookSubscriptions);
    }

    [Fact]
    public async Task Create_ForAnUnknownOrDeactivatedApplication_IsRefused()
    {
        var unknown = await CreateHandler().Handle(
            new CreateWebhookSubscriptionCommand(Guid.NewGuid(), GoodUrl, null, [WebhookEventTypes.SalesInvoicePosted]), CancellationToken.None);
        Assert.Equal("ClientApplication.NotFound", unknown.FirstError.Code);

        await new SetClientApplicationActiveCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock)
            .Handle(new SetClientApplicationActiveCommand(_applicationId, false), CancellationToken.None);

        var inactive = await CreateHandler().Handle(
            new CreateWebhookSubscriptionCommand(_applicationId, GoodUrl, null, [WebhookEventTypes.SalesInvoicePosted]), CancellationToken.None);
        Assert.Equal("ClientApplication.Inactive", inactive.FirstError.Code);
    }

    [Fact]
    public async Task Create_StopsAtTheLimitPerApplication()
    {
        for (var i = 0; i < WebhookRules.MaxSubscriptionsPerApplication; i++)
            await CreateAsync($"https://hooks.example.com/{i}");

        var over = await CreateHandler().Handle(
            new CreateWebhookSubscriptionCommand(_applicationId, GoodUrl, null, [WebhookEventTypes.SalesInvoicePosted]), CancellationToken.None);

        Assert.Equal("Webhook.TooMany", over.FirstError.Code);
    }

    [Fact]
    public void CreateValidator_RequiresAUrlAndAnEvent()
    {
        var validator = new CreateWebhookSubscriptionCommandValidator();

        Assert.False(validator.Validate(new CreateWebhookSubscriptionCommand(Guid.NewGuid(), "", null, ["a"])).IsValid);
        Assert.False(validator.Validate(new CreateWebhookSubscriptionCommand(Guid.NewGuid(), GoodUrl, null, [])).IsValid);
        Assert.False(validator.Validate(new CreateWebhookSubscriptionCommand(Guid.Empty, GoodUrl, null, ["a"])).IsValid);
        Assert.True(validator.Validate(new CreateWebhookSubscriptionCommand(Guid.NewGuid(), GoodUrl, null, ["a"])).IsValid);
    }

    // ------------------------------------------------------------------ update / switch / rotate

    [Fact]
    public async Task Update_AppliesTheSameRulesAsCreate_AndRecordsBeforeAndAfter()
    {
        var created = await CreateAsync();
        var handler = new UpdateWebhookSubscriptionCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock, Options.Create(_options));

        var bad = await handler.Handle(
            new UpdateWebhookSubscriptionCommand(created.Id, "https://10.0.0.1/x", null, [WebhookEventTypes.SalesInvoicePosted]), CancellationToken.None);
        Assert.Equal("Webhook.InvalidUrl", bad.FirstError.Code);

        var noScope = await handler.Handle(
            new UpdateWebhookSubscriptionCommand(created.Id, GoodUrl, null, [WebhookEventTypes.SupplierPaymentMade]), CancellationToken.None);
        Assert.Equal("Webhook.ScopeMissing", noScope.FirstError.Code);

        var ok = await handler.Handle(
            new UpdateWebhookSubscriptionCommand(created.Id, "https://other.example.com/in", "moved", [WebhookEventTypes.SalesInvoicePaid]), CancellationToken.None);
        Assert.True(ok.IsSuccess);

        var stored = await _fixture.DbContext.WebhookSubscriptions.AsNoTracking().SingleAsync();
        Assert.Equal("https://other.example.com/in", stored.Url);
        Assert.Equal([WebhookEventTypes.SalesInvoicePaid], stored.EventTypes.ToArray());
        Assert.Contains(GoodUrl, (await AuditAsync()).Single(a => a.Event == IntegrationAuditEvent.WebhookUpdated).Detail);
    }

    [Fact]
    public async Task Update_OfAnUnknownWebhook_IsNotFound()
    {
        var result = await new UpdateWebhookSubscriptionCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock, Options.Create(_options))
            .Handle(new UpdateWebhookSubscriptionCommand(Guid.NewGuid(), GoodUrl, null, [WebhookEventTypes.SalesInvoicePosted]), CancellationToken.None);

        Assert.Equal("Webhook.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task SetActive_TogglesAndAuditsBothWays()
    {
        var created = await CreateAsync();
        var handler = new SetWebhookSubscriptionActiveCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

        await handler.Handle(new SetWebhookSubscriptionActiveCommand(created.Id, false), CancellationToken.None);
        Assert.False((await _fixture.DbContext.WebhookSubscriptions.AsNoTracking().SingleAsync()).IsActive);

        await handler.Handle(new SetWebhookSubscriptionActiveCommand(created.Id, true), CancellationToken.None);
        Assert.True((await _fixture.DbContext.WebhookSubscriptions.AsNoTracking().SingleAsync()).IsActive);

        var events = (await AuditAsync()).Select(a => a.Event).ToList();
        Assert.Contains(IntegrationAuditEvent.WebhookDeactivated, events);
        Assert.Contains(IntegrationAuditEvent.WebhookReactivated, events);
    }

    [Fact]
    public async Task RotateSecret_IssuesANewOne_AndTheOldOneNoLongerMatchesWhatIsSigned()
    {
        var created = await CreateAsync();

        var rotated = await new RotateWebhookSecretCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock, Signer())
            .Handle(new RotateWebhookSecretCommand(created.Id), CancellationToken.None);

        Assert.True(rotated.IsSuccess);
        Assert.Equal(2, rotated.Value.SecretVersion);
        Assert.NotEqual(created.SigningSecret, rotated.Value.SigningSecret);

        var stored = await _fixture.DbContext.WebhookSubscriptions.AsNoTracking().SingleAsync();
        Assert.Equal(Signer().DeriveSecret(stored.Id, stored.SecretVersion), rotated.Value.SigningSecret);
        Assert.DoesNotContain(rotated.Value.SigningSecret, string.Join('|', (await AuditAsync()).Select(a => a.Detail)));
    }

    // ------------------------------------------------------------------ test ping / requeue

    [Fact]
    public async Task SendTest_QueuesAPingDelivery_ButOnlyForAnActiveWebhook()
    {
        var created = await CreateAsync();
        var handler = new SendTestWebhookCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _clock, Signer());

        Assert.True((await handler.Handle(new SendTestWebhookCommand(created.Id), CancellationToken.None)).IsSuccess);

        var delivery = await _fixture.DbContext.WebhookDeliveries.AsNoTracking().SingleAsync();
        Assert.Equal(WebhookEventTypes.Ping, delivery.EventType);
        Assert.Equal(WebhookDeliveryStatus.Pending, delivery.Status);
        Assert.Contains("webhook.ping", delivery.Payload);

        await new SetWebhookSubscriptionActiveCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock)
            .Handle(new SetWebhookSubscriptionActiveCommand(created.Id, false), CancellationToken.None);

        var off = await handler.Handle(new SendTestWebhookCommand(created.Id), CancellationToken.None);
        Assert.Equal("Webhook.Inactive", off.FirstError.Code);
    }

    private async Task<(Guid SubscriptionId, WebhookDelivery Delivery)> ParkedDeliveryAsync()
    {
        var created = await CreateAsync();
        var delivery = WebhookDelivery.Queue(created.Id, Guid.NewGuid(), WebhookEventTypes.SalesInvoicePosted, "{}", Start);

        for (var i = 0; i < WebhookDelivery.MaxAttempts; i++)
            delivery.RecordFailure(500, "HTTP 500", Start);

        _fixture.DbContext.WebhookDeliveries.Add(delivery);
        await _fixture.DbContext.SaveChangesAsync();

        return (created.Id, delivery);
    }

    [Fact]
    public async Task Requeue_PutsAParkedDeliveryBack_AndAuditsIt()
    {
        var (subscriptionId, delivery) = await ParkedDeliveryAsync();

        var result = await new RequeueWebhookDeliveryCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock)
            .Handle(new RequeueWebhookDeliveryCommand(subscriptionId, delivery.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        var stored = await _fixture.DbContext.WebhookDeliveries.AsNoTracking().SingleAsync();
        Assert.Equal(WebhookDeliveryStatus.Pending, stored.Status);
        Assert.Equal(0, stored.Attempts);
        Assert.Contains(IntegrationAuditEvent.WebhookDeliveryRequeued, (await AuditAsync()).Select(a => a.Event));
    }

    [Fact]
    public async Task Requeue_RefusesADeliveryThatIsNotFailed_OneOfAnotherWebhook_AndAnInactiveWebhook()
    {
        var created = await CreateAsync();
        var pending = WebhookDelivery.Queue(created.Id, Guid.NewGuid(), WebhookEventTypes.SalesInvoicePosted, "{}", Start);
        _fixture.DbContext.WebhookDeliveries.Add(pending);
        await _fixture.DbContext.SaveChangesAsync();
        var handler = new RequeueWebhookDeliveryCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock);

        var notFailed = await handler.Handle(new RequeueWebhookDeliveryCommand(created.Id, pending.Id), CancellationToken.None);
        Assert.Equal("WebhookDelivery.NotFailed", notFailed.FirstError.Code);

        var wrongWebhook = await handler.Handle(new RequeueWebhookDeliveryCommand(Guid.NewGuid(), pending.Id), CancellationToken.None);
        Assert.Equal("WebhookDelivery.NotFound", wrongWebhook.FirstError.Code);

        var (subscriptionId, parked) = await ParkedDeliveryAsync();
        await new SetWebhookSubscriptionActiveCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock)
            .Handle(new SetWebhookSubscriptionActiveCommand(subscriptionId, false), CancellationToken.None);

        var inactive = await handler.Handle(new RequeueWebhookDeliveryCommand(subscriptionId, parked.Id), CancellationToken.None);
        Assert.Equal("Webhook.Inactive", inactive.FirstError.Code);
    }

    // ------------------------------------------------------------------ queries

    [Fact]
    public async Task List_ShowsDeliveryCounts_AndNeverASecret()
    {
        var created = await CreateAsync();
        var delivered = WebhookDelivery.Queue(created.Id, Guid.NewGuid(), WebhookEventTypes.SalesInvoicePosted, "{}", Start);
        delivered.RecordSuccess(200, Start.AddMinutes(2));
        var pending = WebhookDelivery.Queue(created.Id, Guid.NewGuid(), WebhookEventTypes.SalesInvoicePosted, "{}", Start);
        _fixture.DbContext.WebhookDeliveries.AddRange(delivered, pending);
        await _fixture.DbContext.SaveChangesAsync();

        var result = await new ListWebhookSubscriptionsQueryHandler(_fixture.DbContext)
            .Handle(new ListWebhookSubscriptionsQuery(), CancellationToken.None);

        var row = Assert.Single(result.Value);
        Assert.Equal("POS", row.ApplicationName);
        Assert.Equal((1, 1, 0), (row.Pending, row.Delivered, row.Failed));
        Assert.Equal(Start.AddMinutes(2), row.LastDeliveredAt);
        Assert.DoesNotContain("whsec_", System.Text.Json.JsonSerializer.Serialize(result.Value));
    }

    [Fact]
    public async Task Deliveries_AreNewestFirst_ScopedToOneWebhook_AndCarryNoPayload()
    {
        var created = await CreateAsync();
        var first = WebhookDelivery.Queue(created.Id, Guid.NewGuid(), WebhookEventTypes.SalesInvoicePosted, "{\"secret\":\"business-data\"}", Start);
        await _fixture.DbContext.WebhookDeliveries.AddAsync(first);
        await _fixture.DbContext.SaveChangesAsync();
        var second = WebhookDelivery.Queue(created.Id, Guid.NewGuid(), WebhookEventTypes.SalesInvoicePaid, "{}", Start);
        await _fixture.DbContext.WebhookDeliveries.AddAsync(second);
        await _fixture.DbContext.SaveChangesAsync();

        var result = await new ListWebhookDeliveriesQueryHandler(_fixture.DbContext)
            .Handle(new ListWebhookDeliveriesQuery(created.Id), CancellationToken.None);

        Assert.Equal([WebhookEventTypes.SalesInvoicePaid, WebhookEventTypes.SalesInvoicePosted], result.Value.Select(d => d.EventType).ToArray());
        Assert.DoesNotContain("business-data", System.Text.Json.JsonSerializer.Serialize(result.Value));

        var other = await new ListWebhookDeliveriesQueryHandler(_fixture.DbContext)
            .Handle(new ListWebhookDeliveriesQuery(Guid.NewGuid()), CancellationToken.None);
        Assert.Empty(other.Value);
    }

    [Fact]
    public async Task EventTypes_ListsEverySubscribableEventWithItsScope()
    {
        var result = await new ListWebhookEventTypesQueryHandler().Handle(new ListWebhookEventTypesQuery(), CancellationToken.None);

        Assert.Equal(WebhookEventTypes.All.Count, result.Value.Count);
        Assert.DoesNotContain(result.Value, e => e.Type == WebhookEventTypes.Ping);
        Assert.All(result.Value, e => Assert.True(IntegrationScopes.IsGrantable(e.RequiredScope), e.Type));
    }
}
