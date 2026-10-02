using System.Globalization;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Integrations.Webhooks;
using GreenLand.Domain.Events.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Integration;

/// <summary>
/// Bridges the Billing facts other systems care about onto the integration boundary (spec §98), the same way
/// Inventory domain events reach the outbox: the versioned envelope is staged in the transaction that made the
/// change, and what subscribes to it -- today the webhook fan-out -- runs from there. Payloads carry identifiers,
/// numbers and amounts only, never a name, a description or any free text.
/// </summary>
internal static class BillingEnvelope
{
    public static IntegrationEvent Build(
        string eventType, string aggregateType, Guid aggregateId, DateTimeOffset occurredAt,
        IReadOnlyDictionary<string, string> payload, ICorrelationContext correlation, ICurrentUserService currentUser) =>
        new(
            EventId: Guid.CreateVersion7(),
            EventType: eventType,
            SchemaVersion: WebhookEventTypes.SchemaVersion,
            OccurredAt: occurredAt,
            AggregateType: aggregateType,
            AggregateId: aggregateId,
            CorrelationId: correlation.CorrelationId,
            Payload: payload,
            CausationId: correlation.CausationId,
            ActorId: currentUser.UserId);

    public static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    public static string Date(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

public sealed class SalesInvoicePostedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<SalesInvoicePostedDomainEvent>>
{
    public Task Handle(DomainEventNotification<SalesInvoicePostedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return publisher.PublishAsync(
            BillingEnvelope.Build(WebhookEventTypes.SalesInvoicePosted, "SalesInvoice", e.SalesInvoiceId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["salesInvoiceId"] = e.SalesInvoiceId.ToString(),
                    ["number"] = e.Number,
                    ["customerId"] = e.CustomerId.ToString(),
                    ["amount"] = BillingEnvelope.Number(e.Amount),
                    ["invoiceDate"] = BillingEnvelope.Date(e.InvoiceDate),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class SalesInvoicePaidToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<SalesInvoicePaidDomainEvent>>
{
    public Task Handle(DomainEventNotification<SalesInvoicePaidDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return publisher.PublishAsync(
            BillingEnvelope.Build(WebhookEventTypes.SalesInvoicePaid, "SalesInvoice", e.SalesInvoiceId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["salesInvoiceId"] = e.SalesInvoiceId.ToString(),
                    ["number"] = e.Number,
                    ["customerId"] = e.CustomerId.ToString(),
                    ["amount"] = BillingEnvelope.Number(e.Amount),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class PurchaseInvoicePostedToOutboxHandler(
    IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<PurchaseInvoicePostedDomainEvent>>
{
    public Task Handle(DomainEventNotification<PurchaseInvoicePostedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return publisher.PublishAsync(
            BillingEnvelope.Build(WebhookEventTypes.PurchaseInvoicePosted, "PurchaseInvoice", e.PurchaseInvoiceId, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["purchaseInvoiceId"] = e.PurchaseInvoiceId.ToString(),
                    ["number"] = e.Number,
                    ["supplierId"] = e.SupplierId.ToString(),
                    ["amount"] = BillingEnvelope.Number(e.Amount),
                    ["invoiceDate"] = BillingEnvelope.Date(e.InvoiceDate),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

/// <summary>Read after the save, because a payment's total is not final until its allocations have been added.</summary>
public sealed class CustomerPaymentReceivedToOutboxHandler(
    IApplicationDbContext dbContext, IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<CustomerPaymentReceivedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<CustomerPaymentReceivedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        var payment = await dbContext.CustomerPayments.AsNoTracking().FirstOrDefaultAsync(p => p.Id == e.CustomerPaymentId, cancellationToken);

        if (payment is null)
            return;

        await publisher.PublishAsync(
            BillingEnvelope.Build(WebhookEventTypes.CustomerPaymentReceived, "CustomerPayment", payment.Id, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["customerPaymentId"] = payment.Id.ToString(),
                    ["number"] = payment.Number,
                    ["customerId"] = payment.CustomerId.ToString(),
                    ["amount"] = BillingEnvelope.Number(payment.Amount),
                    ["paymentDate"] = BillingEnvelope.Date(payment.PaymentDate),
                },
                correlation, currentUser),
            cancellationToken);
    }
}

public sealed class SupplierPaymentMadeToOutboxHandler(
    IApplicationDbContext dbContext, IIntegrationEventPublisher publisher, ICorrelationContext correlation, ICurrentUserService currentUser)
    : INotificationHandler<DomainEventNotification<SupplierPaymentMadeDomainEvent>>
{
    public async Task Handle(DomainEventNotification<SupplierPaymentMadeDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        var payment = await dbContext.SupplierPayments.AsNoTracking().FirstOrDefaultAsync(p => p.Id == e.SupplierPaymentId, cancellationToken);

        if (payment is null)
            return;

        await publisher.PublishAsync(
            BillingEnvelope.Build(WebhookEventTypes.SupplierPaymentMade, "SupplierPayment", payment.Id, e.OccurredOn,
                new Dictionary<string, string>
                {
                    ["supplierPaymentId"] = payment.Id.ToString(),
                    ["number"] = payment.Number,
                    ["supplierId"] = payment.SupplierId.ToString(),
                    ["amount"] = BillingEnvelope.Number(payment.Amount),
                    ["paymentDate"] = BillingEnvelope.Date(payment.PaymentDate),
                },
                correlation, currentUser),
            cancellationToken);
    }
}
