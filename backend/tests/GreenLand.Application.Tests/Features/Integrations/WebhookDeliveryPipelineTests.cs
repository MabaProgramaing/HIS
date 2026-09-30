using GreenLand.Application.Common.Models;
using System.Text.Json;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Features.Billing.Integration;
using GreenLand.Application.Features.Integrations;
using GreenLand.Application.Features.Integrations.ClientApplications.Commands.CreateClientApplication;
using GreenLand.Application.Features.Integrations.Webhooks;
using GreenLand.Application.Features.Integrations.Webhooks.Commands.CreateWebhookSubscription;
using GreenLand.Application.Tests.TestDoubles;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Integration;
using GreenLand.Domain.Entities.Shared;
using GreenLand.Domain.Events.Billing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GreenLand.Application.Tests.Features.Integrations;

/// <summary>
/// From a Billing fact to a signed request on the wire: the event is staged, fanned out to whoever may hear it,
/// and delivered with retries. The HTTP call itself is the only thing faked.
/// </summary>
public class WebhookDeliveryPipelineTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 9, 21, 12, 0, 0, TimeSpan.Zero);

    private sealed class FakeSender : IWebhookSender
    {
        public List<WebhookRequest> Requests { get; } = [];

        public Queue<WebhookSendResult> Results { get; } = new();

        public Exception? Throw { get; set; }

        public Task<WebhookSendResult> SendAsync(WebhookRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);

            if (Throw is not null)
                throw Throw;

            return Task.FromResult(Results.Count > 0 ? Results.Dequeue() : WebhookSendResult.Ok(200));
        }
    }

    private readonly SqliteInMemoryFixture _fixture = new();
    private readonly MutableDateTimeProvider _clock = new(Start);
    private readonly FakeCurrentUserService _currentUser = new();
    private readonly FakeSender _sender = new();
    private readonly WebhookOptions _options = new() { SigningKey = "0123456789abcdef0123456789abcdef-server-key" };
    private Guid _applicationId;

    public WebhookDeliveryPipelineTests()
    {
        _fixture.DbContext.Permissions.AddRange(
            Permission.Create("billing:sales-invoices:read", "Read sales invoices"),
            Permission.Create("billing:customer-payments:read", "Read customer payments"),
            Permission.Create("billing:purchase-invoices:read", "Read purchase invoices"));
        _fixture.DbContext.SaveChanges();
    }

    public void Dispose() => _fixture.Dispose();

    private WebhookSigner Signer() => new(Options.Create(_options));

    private WebhookFanOutHandler FanOut() => new(_fixture.DbContext, _clock);

    private WebhookDispatcher Dispatcher() =>
        new(_fixture.DbContext, _sender, Signer(), _clock, NullLogger<WebhookDispatcher>.Instance);

    private async Task<Guid> ApplicationAsync(string name, params string[] scopes)
    {
        var result = await new CreateClientApplicationCommandHandler(_fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock)
            .Handle(new CreateClientApplicationCommand(name, null, scopes), CancellationToken.None);

        return result.Value;
    }

    private async Task<Guid> SubscribeAsync(Guid applicationId, params string[] events)
    {
        var result = await new CreateWebhookSubscriptionCommandHandler(
                _fixture.DbContext, _fixture.UnitOfWork, _currentUser, _clock, Signer(), Options.Create(_options))
            .Handle(new CreateWebhookSubscriptionCommand(applicationId, "https://hooks.example.com/in", null, events), CancellationToken.None);

        Assert.True(result.IsSuccess, result.IsFailure ? result.FirstError.Message : null);
        return result.Value.Id;
    }

    private static IntegrationEvent Event(string type, Guid? eventId = null) =>
        new(eventId ?? Guid.CreateVersion7(), type, 1, Start, "SalesInvoice", Guid.NewGuid(), Guid.NewGuid(),
            new Dictionary<string, string> { ["number"] = "INV-1", ["amount"] = "100.0000" });

    private Task PublishAsync(IntegrationEvent e) => FanOut().Handle(new IntegrationEventNotification(e), CancellationToken.None);

    private Task<List<WebhookDelivery>> DeliveriesAsync() => _fixture.DbContext.WebhookDeliveries.AsNoTracking().ToListAsync();

    // ------------------------------------------------------------------ fan-out

    [Fact]
    public async Task AnEvent_IsQueuedOncePerInterestedSubscription_WithAFixedBody()
    {
        var pos = await ApplicationAsync("POS", "billing:sales-invoices:read");
        var shop = await ApplicationAsync("Shop", "billing:sales-invoices:read");
        var posHook = await SubscribeAsync(pos, WebhookEventTypes.SalesInvoicePosted);
        await SubscribeAsync(shop, WebhookEventTypes.SalesInvoicePaid);

        var e = Event(WebhookEventTypes.SalesInvoicePosted);
        await PublishAsync(e);

        var delivery = Assert.Single(await DeliveriesAsync());
        Assert.Equal(posHook, delivery.WebhookSubscriptionId);
        Assert.Equal(e.EventId, delivery.EventId);
        Assert.Equal(WebhookDeliveryStatus.Pending, delivery.Status);

        using var body = JsonDocument.Parse(delivery.Payload);
        Assert.Equal(e.EventId, body.RootElement.GetProperty("id").GetGuid());
        Assert.Equal(WebhookEventTypes.SalesInvoicePosted, body.RootElement.GetProperty("type").GetString());
        Assert.Equal(1, body.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("INV-1", body.RootElement.GetProperty("data").GetProperty("number").GetString());
    }

    [Fact]
    public async Task AnEventNobodyListensFor_AndAnEventThatIsNotABillingWebhookEvent_QueueNothing()
    {
        var app = await ApplicationAsync("POS", "billing:sales-invoices:read");
        await SubscribeAsync(app, WebhookEventTypes.SalesInvoicePosted);

        await PublishAsync(Event(WebhookEventTypes.SalesInvoicePaid));
        await PublishAsync(Event("Inventory.PurchaseOrder.Approved.v1"));
        await PublishAsync(Event(WebhookEventTypes.Ping));

        Assert.Empty(await DeliveriesAsync());
    }

    [Fact]
    public async Task ASwitchedOffWebhook_IsNotSentNewEvents()
    {
        var app = await ApplicationAsync("POS", "billing:sales-invoices:read");
        var hook = await SubscribeAsync(app, WebhookEventTypes.SalesInvoicePosted);
        (await _fixture.DbContext.WebhookSubscriptions.SingleAsync(s => s.Id == hook)).Deactivate();
        await _fixture.DbContext.SaveChangesAsync();

        await PublishAsync(Event(WebhookEventTypes.SalesInvoicePosted));

        Assert.Empty(await DeliveriesAsync());
    }

    [Fact]
    public async Task ADeactivatedApplication_HearsNothing()
    {
        var app = await ApplicationAsync("POS", "billing:sales-invoices:read");
        await SubscribeAsync(app, WebhookEventTypes.SalesInvoicePosted);
        (await _fixture.DbContext.ClientApplications.SingleAsync()).Deactivate();
        await _fixture.DbContext.SaveChangesAsync();

        await PublishAsync(Event(WebhookEventTypes.SalesInvoicePosted));

        Assert.Empty(await DeliveriesAsync());
    }

    /// <summary>Taking a scope away must silence the matching webhooks at once, not just stop new ones being created.</summary>
    [Fact]
    public async Task AnApplicationThatLosesTheScope_StopsHearingAboutThatData()
    {
        var app = await ApplicationAsync("POS", "billing:sales-invoices:read", "billing:customer-payments:read");
        await SubscribeAsync(app, WebhookEventTypes.SalesInvoicePosted, WebhookEventTypes.CustomerPaymentReceived);

        (await _fixture.DbContext.ClientApplications.SingleAsync()).Update(null, ["billing:sales-invoices:read"]);
        await _fixture.DbContext.SaveChangesAsync();

        await PublishAsync(Event(WebhookEventTypes.SalesInvoicePosted));
        await PublishAsync(Event(WebhookEventTypes.CustomerPaymentReceived));

        var delivery = Assert.Single(await DeliveriesAsync());
        Assert.Equal(WebhookEventTypes.SalesInvoicePosted, delivery.EventType);
    }

    [Fact]
    public async Task TheSameEventPublishedTwice_CannotBeSentTwiceToOneSubscription()
    {
        var app = await ApplicationAsync("POS", "billing:sales-invoices:read");
        await SubscribeAsync(app, WebhookEventTypes.SalesInvoicePosted);
        var e = Event(WebhookEventTypes.SalesInvoicePosted);

        await PublishAsync(e);

        await Assert.ThrowsAsync<UniqueConstraintViolationException>(() => PublishAsync(e));
    }

    // ------------------------------------------------------------------ dispatch

    private async Task<WebhookDelivery> QueueOneAsync(params string[] extraScopes)
    {
        var app = await ApplicationAsync("POS", ["billing:sales-invoices:read", .. extraScopes]);
        await SubscribeAsync(app, WebhookEventTypes.SalesInvoicePosted);
        await PublishAsync(Event(WebhookEventTypes.SalesInvoicePosted));

        return (await DeliveriesAsync()).Single();
    }

    [Fact]
    public async Task ADueDelivery_IsSentSignedTheWayAReceiverVerifies_AndMarkedDelivered()
    {
        var queued = await QueueOneAsync();
        var subscription = await _fixture.DbContext.WebhookSubscriptions.AsNoTracking().SingleAsync();

        var attempted = await Dispatcher().DispatchDueAsync();

        Assert.Equal(1, attempted);
        var request = Assert.Single(_sender.Requests);
        Assert.Equal("https://hooks.example.com/in", request.Url);
        Assert.Equal(queued.Payload, request.Body);
        Assert.Equal(queued.EventId.ToString(), request.Headers["X-Webhook-Id"]);
        Assert.Equal(WebhookEventTypes.SalesInvoicePosted, request.Headers["X-Webhook-Event"]);

        var timestamp = long.Parse(request.Headers["X-Webhook-Timestamp"]);
        Assert.Equal(Start.ToUnixTimeSeconds(), timestamp);
        Assert.Equal(
            WebhookSigner.Sign(Signer().DeriveSecret(subscription.Id, subscription.SecretVersion), timestamp, queued.Payload),
            request.Headers["X-Webhook-Signature"]);

        var stored = (await DeliveriesAsync()).Single();
        Assert.Equal(WebhookDeliveryStatus.Delivered, stored.Status);
        Assert.Equal(200, stored.LastStatusCode);
    }

    [Fact]
    public async Task ARotatedSecret_SignsTheNextDeliveryWithTheNewOne()
    {
        var queued = await QueueOneAsync();
        var subscription = await _fixture.DbContext.WebhookSubscriptions.SingleAsync();
        var before = Signer().DeriveSecret(subscription.Id, subscription.SecretVersion);
        subscription.RotateSecret();
        await _fixture.DbContext.SaveChangesAsync();

        await Dispatcher().DispatchDueAsync();

        var request = Assert.Single(_sender.Requests);
        var timestamp = long.Parse(request.Headers["X-Webhook-Timestamp"]);
        Assert.NotEqual(WebhookSigner.Sign(before, timestamp, queued.Payload), request.Headers["X-Webhook-Signature"]);
        Assert.Equal(
            WebhookSigner.Sign(Signer().DeriveSecret(subscription.Id, 2), timestamp, queued.Payload),
            request.Headers["X-Webhook-Signature"]);
    }

    [Fact]
    public async Task ARefusal_IsRecordedAndRetriedAfterThePause_WithTheSameBodyAndEventId()
    {
        await QueueOneAsync();
        _sender.Results.Enqueue(WebhookSendResult.Failed(503, "HTTP 503"));

        await Dispatcher().DispatchDueAsync();

        var afterFirst = (await DeliveriesAsync()).Single();
        Assert.Equal(WebhookDeliveryStatus.Pending, afterFirst.Status);
        Assert.Equal(1, afterFirst.Attempts);
        Assert.Equal(503, afterFirst.LastStatusCode);
        Assert.Equal(Start.AddMinutes(1), afterFirst.NextAttemptAt);

        // Not due yet: a second tick a moment later sends nothing.
        _clock.UtcNow = Start.AddSeconds(30);
        Assert.Equal(0, await Dispatcher().DispatchDueAsync());
        Assert.Single(_sender.Requests);

        _clock.UtcNow = Start.AddMinutes(1);
        Assert.Equal(1, await Dispatcher().DispatchDueAsync());

        Assert.Equal(2, _sender.Requests.Count);
        Assert.Equal(_sender.Requests[0].Body, _sender.Requests[1].Body);
        Assert.Equal(_sender.Requests[0].Headers["X-Webhook-Id"], _sender.Requests[1].Headers["X-Webhook-Id"]);
        Assert.Equal(WebhookDeliveryStatus.Delivered, (await DeliveriesAsync()).Single().Status);
    }

    [Fact]
    public async Task ADeadReceiver_IsTriedAFixedNumberOfTimes_ThenParked()
    {
        await QueueOneAsync();

        for (var i = 0; i < WebhookDelivery.MaxAttempts + 3; i++)
        {
            _sender.Results.Enqueue(WebhookSendResult.Failed(null, "Could not reach the receiver."));
            await Dispatcher().DispatchDueAsync();
            _clock.UtcNow = _clock.UtcNow.AddHours(7);
        }

        var stored = (await DeliveriesAsync()).Single();
        Assert.Equal(WebhookDeliveryStatus.Failed, stored.Status);
        Assert.Equal(WebhookDelivery.MaxAttempts, stored.Attempts);
        Assert.Equal(WebhookDelivery.MaxAttempts, _sender.Requests.Count);
    }

    [Fact]
    public async Task ASenderThatThrows_CountsAsAFailedAttempt_AndDoesNotStopTheBatch()
    {
        var app = await ApplicationAsync("POS", "billing:sales-invoices:read");
        await SubscribeAsync(app, WebhookEventTypes.SalesInvoicePosted);
        await PublishAsync(Event(WebhookEventTypes.SalesInvoicePosted));
        await PublishAsync(Event(WebhookEventTypes.SalesInvoicePosted));
        _sender.Throw = new InvalidOperationException("boom");

        var attempted = await Dispatcher().DispatchDueAsync();

        Assert.Equal(2, attempted);
        Assert.All(await DeliveriesAsync(), d =>
        {
            Assert.Equal(1, d.Attempts);
            Assert.Equal(WebhookDeliveryStatus.Pending, d.Status);
            Assert.Equal("InvalidOperationException", d.LastError);
        });
    }

    [Fact]
    public async Task ADeliveryForASwitchedOffWebhook_IsParkedWithoutBeingSent_AndCanBeRequeued()
    {
        await QueueOneAsync();
        (await _fixture.DbContext.WebhookSubscriptions.SingleAsync()).Deactivate();
        await _fixture.DbContext.SaveChangesAsync();

        await Dispatcher().DispatchDueAsync();

        Assert.Empty(_sender.Requests);
        var stored = (await DeliveriesAsync()).Single();
        Assert.Equal(WebhookDeliveryStatus.Failed, stored.Status);
        Assert.Equal(0, stored.Attempts);
    }

    [Fact]
    public async Task WithoutAServerSigningKey_NothingIsSent()
    {
        await QueueOneAsync();
        _options.SigningKey = null;

        Assert.Equal(0, await Dispatcher().DispatchDueAsync());

        Assert.Empty(_sender.Requests);
        Assert.Equal(WebhookDeliveryStatus.Pending, (await DeliveriesAsync()).Single().Status);
    }

    [Fact]
    public void TheBody_IsPlainJsonWithNoSecretsAndAStableShape()
    {
        var id = Guid.NewGuid();

        var body = WebhookDispatcher.BuildBody(id, WebhookEventTypes.SalesInvoicePaid, Start, new Dictionary<string, string> { ["number"] = "INV-9" });

        using var doc = JsonDocument.Parse(body);
        Assert.Equal(
            ["id", "type", "schemaVersion", "occurredAt", "data"],
            doc.RootElement.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Equal(id, doc.RootElement.GetProperty("id").GetGuid());
    }

    // ------------------------------------------------------------------ Billing facts -> integration events

    private (RecordingIntegrationEventPublisher Publisher, FakeCorrelationContext Correlation) Bridge() => (new(), new());

    [Fact]
    public async Task ASalesInvoicePosting_BecomesAnEventWithOnlyIdentifiersNumbersAndAmounts()
    {
        var (publisher, correlation) = Bridge();
        var customerId = Guid.NewGuid();
        var invoiceId = Guid.NewGuid();

        await new SalesInvoicePostedToOutboxHandler(publisher, correlation, _currentUser).Handle(
            new DomainEventNotification<SalesInvoicePostedDomainEvent>(
                new SalesInvoicePostedDomainEvent(invoiceId, "INV-7", customerId, 1234.5m, new DateOnly(2026, 9, 21))),
            CancellationToken.None);

        var e = Assert.Single(publisher.Published);
        Assert.Equal(WebhookEventTypes.SalesInvoicePosted, e.EventType);
        Assert.Equal(invoiceId, e.AggregateId);
        Assert.Equal(correlation.CorrelationId, e.CorrelationId);
        Assert.Equal("1234.5", e.Payload["amount"]);
        Assert.Equal("2026-09-21", e.Payload["invoiceDate"]);
        Assert.Equal(customerId.ToString(), e.Payload["customerId"]);
        Assert.Equal(
            ["amount", "customerId", "invoiceDate", "number", "salesInvoiceId"],
            e.Payload.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public async Task PaidAndPurchaseInvoiceEvents_AreBridgedToo()
    {
        var (publisher, correlation) = Bridge();

        await new SalesInvoicePaidToOutboxHandler(publisher, correlation, _currentUser).Handle(
            new DomainEventNotification<SalesInvoicePaidDomainEvent>(new SalesInvoicePaidDomainEvent(Guid.NewGuid(), "INV-1", Guid.NewGuid(), 10m)),
            CancellationToken.None);
        await new PurchaseInvoicePostedToOutboxHandler(publisher, correlation, _currentUser).Handle(
            new DomainEventNotification<PurchaseInvoicePostedDomainEvent>(
                new PurchaseInvoicePostedDomainEvent(Guid.NewGuid(), "PINV-1", Guid.NewGuid(), 20m, new DateOnly(2026, 9, 21))),
            CancellationToken.None);

        Assert.Equal(
            [WebhookEventTypes.SalesInvoicePaid, WebhookEventTypes.PurchaseInvoicePosted],
            publisher.Published.Select(p => p.EventType).ToArray());
    }

    /// <summary>A payment's total is only final once its allocations are added, so the bridge reads it after the save.</summary>
    [Fact]
    public async Task ACustomerPaymentEvent_CarriesTheSavedTotal_NotTheEmptyOneItWasCreatedWith()
    {
        await _fixture.DbContext.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = OFF");
        var payment = CustomerPayment.Create(
            id => $"RCPT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 9, 21), Guid.NewGuid(), Guid.NewGuid());
        payment.AddAllocation(Guid.NewGuid(), 30m);
        payment.AddAllocation(Guid.NewGuid(), 12.5m);
        _fixture.DbContext.CustomerPayments.Add(payment);
        await _fixture.DbContext.SaveChangesAsync();
        var (publisher, correlation) = Bridge();

        await new CustomerPaymentReceivedToOutboxHandler(_fixture.DbContext, publisher, correlation, _currentUser).Handle(
            new DomainEventNotification<CustomerPaymentReceivedDomainEvent>(new CustomerPaymentReceivedDomainEvent(payment.Id)),
            CancellationToken.None);

        var e = Assert.Single(publisher.Published);
        Assert.Equal(WebhookEventTypes.CustomerPaymentReceived, e.EventType);
        Assert.Equal(42.5m, decimal.Parse(e.Payload["amount"], System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(payment.Number, e.Payload["number"]);
    }

    [Fact]
    public async Task ASupplierPaymentEvent_CarriesTheSavedTotal_AndAMissingPaymentPublishesNothing()
    {
        await _fixture.DbContext.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = OFF");
        var payment = SupplierPayment.Create(
            id => $"PMT-{id:N}"[..8], Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 9, 21), Guid.NewGuid(), Guid.NewGuid());
        payment.AddAllocation(Guid.NewGuid(), 99m);
        _fixture.DbContext.SupplierPayments.Add(payment);
        await _fixture.DbContext.SaveChangesAsync();
        var (publisher, correlation) = Bridge();
        var handler = new SupplierPaymentMadeToOutboxHandler(_fixture.DbContext, publisher, correlation, _currentUser);

        await handler.Handle(
            new DomainEventNotification<SupplierPaymentMadeDomainEvent>(new SupplierPaymentMadeDomainEvent(payment.Id)), CancellationToken.None);
        await handler.Handle(
            new DomainEventNotification<SupplierPaymentMadeDomainEvent>(new SupplierPaymentMadeDomainEvent(Guid.NewGuid())), CancellationToken.None);

        var e = Assert.Single(publisher.Published);
        Assert.Equal(WebhookEventTypes.SupplierPaymentMade, e.EventType);
        Assert.Equal(99m, decimal.Parse(e.Payload["amount"], System.Globalization.CultureInfo.InvariantCulture));
    }
}
