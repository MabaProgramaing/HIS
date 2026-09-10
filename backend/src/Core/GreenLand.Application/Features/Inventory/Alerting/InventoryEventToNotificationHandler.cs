using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Inventory.Alerting;

/// <summary>
/// Turns inventory events into notifications somebody actually receives.
///
/// Roughly forty inventory domain events are raised, wrapped in an envelope and written to the
/// outbox — low stock, expiry approaching, temperature excursion, shipment delayed, recall activated
/// — and until now every one of them was consumed by nobody. <c>StockLowDetectedDomainEvent</c> says
/// so in its own doc comment: "no local notification engine". The events were never the gap; the
/// statement of who to tell was, and that is <see cref="Domain.Entities.Inventory.InventoryAlertRule"/>.
///
/// It reuses Workflow's notification rather than HR's on purpose. HR's requires a non-empty
/// RecipientEmployeeId and an HR-specific type enum, so an inventory alert would have to invent an
/// employee for a warehouse event; Workflow's is already addressed to a user with a free-text
/// category and a deep link.
///
/// Silence is the correct behaviour when no rule matches. An event with nobody configured to hear it
/// is not an error — it is a hospital that has not asked to be told, and inventing a recipient would
/// be worse than saying nothing.
/// </summary>
public sealed class InventoryEventToNotificationHandler(
    IApplicationDbContext dbContext,
    IInboxGuard inboxGuard,
    ILogger<InventoryEventToNotificationHandler> logger)
    : INotificationHandler<IntegrationEventNotification>
{
    private const string Source = "inventory-alerts";

    /// <summary>The category inventory alerts are filed under, for per-user notification preferences.</summary>
    public const string Category = "inventory-alert";

    public async Task Handle(IntegrationEventNotification notification, CancellationToken cancellationToken)
    {
        var message = notification.Event;

        if (!InventoryAlertCatalog.IsAlertable(message.EventType))
            return;

        var messageId = message.EventId.ToString();

        if (await inboxGuard.AlreadyProcessedAsync(messageId, Source, cancellationToken))
            return;

        var rules = await dbContext.InventoryAlertRules.AsNoTracking()
            .Where(r => r.EventType == message.EventType
                        && r.IsActive
                        && (r.FacilityId == message.FacilityId || r.FacilityId == null))
            .Select(r => new { r.FacilityId, r.RecipientRoleId })
            .ToListAsync(cancellationToken);

        // A facility that has said who to tell overrides the group-wide default rather than adding to
        // it, so one event does not notify both the site and head office by accident.
        var applicable = rules.Any(r => r.FacilityId == message.FacilityId)
            ? rules.Where(r => r.FacilityId == message.FacilityId).ToList()
            : rules.Where(r => r.FacilityId == null).ToList();

        if (applicable.Count == 0)
            return;

        var roleIds = applicable.Select(r => r.RecipientRoleId).Distinct().ToList();

        var recipientIds = await dbContext.AppUsers.AsNoTracking()
            .Where(u => u.IsActive && u.Roles.Any(role => roleIds.Contains(role.Id)))
            .Select(u => u.Id)
            .ToListAsync(cancellationToken);

        if (recipientIds.Count == 0)
        {
            logger.LogInformation(
                "Inventory alert {EventType} matched a rule but its role has no active members; nobody was notified.",
                message.EventType);

            return;
        }

        var title = InventoryAlertCatalog.TitleFor(message.EventType);
        var body = InventoryAlertCatalog.BodyFor(message);

        foreach (var recipientId in recipientIds)
        {
            dbContext.WorkflowNotifications.Add(
                WorkflowNotification.Create(
                    recipientId, title, body, Category,
                    deepLink: InventoryAlertCatalog.DeepLinkFor(message)));
        }

        await inboxGuard.MarkProcessedAsync(messageId, Source, message.EventType, cancellationToken: cancellationToken);

        // The notifications and the inbox mark commit together: a partial save would either notify
        // twice on redelivery or record a delivery that never happened.
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
