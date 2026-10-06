using GreenLand.Application.Common.Integration;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Notifications;
using GreenLand.Domain.Entities.Workflow;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Alerting;

/// <summary>
/// Turns catalogued events into notifications somebody actually receives.
///
/// Built for inventory first (HIS-041): roughly forty inventory domain events were raised, wrapped
/// in an envelope and written to the outbox — and every one of them was consumed by nobody. The
/// events were never the gap; the statement of who to tell was, and that is
/// <see cref="Domain.Entities.Inventory.InventoryAlertRule"/>. Pharmacy (HIS-057) rides the same
/// rules table and the same handler: the catalogue says which module an event belongs to, the rule
/// says which role at which facility hears it.
///
/// It reuses Workflow's notification rather than HR's on purpose. HR's requires a non-empty
/// RecipientEmployeeId and an HR-specific type enum, so an alert would have to invent an employee
/// for a warehouse event; Workflow's is already addressed to a user with a free-text category and a
/// deep link.
///
/// Silence is the correct behaviour when no rule matches. An event with nobody configured to hear it
/// is not an error — it is a hospital that has not asked to be told, and inventing a recipient would
/// be worse than saying nothing.
/// </summary>
public sealed class AlertEventToNotificationHandler(
    IApplicationDbContext dbContext,
    IInboxGuard inboxGuard,
    ILogger<AlertEventToNotificationHandler> logger)
    : INotificationHandler<IntegrationEventNotification>
{
    /// <summary>The category inventory alerts are filed under, for per-user notification preferences.</summary>
    public const string InventoryCategory = NotificationCategories.InventoryAlert;

    /// <summary>The category pharmacy alerts are filed under.</summary>
    public const string PharmacyCategory = NotificationCategories.PharmacyAlert;

    public static string CategoryFor(AlertModule module) => module switch
    {
        AlertModule.Pharmacy => PharmacyCategory,
        _ => InventoryCategory,
    };

    // The inbox source stays what HIS-041 wrote for inventory, so a message delivered again after
    // the upgrade is still recognised as already processed; pharmacy gets its own.
    private static string SourceFor(AlertModule module) => module switch
    {
        AlertModule.Pharmacy => "pharmacy-alerts",
        _ => "inventory-alerts",
    };

    public async Task Handle(IntegrationEventNotification notification, CancellationToken cancellationToken)
    {
        var message = notification.Event;

        if (AlertCatalog.ModuleFor(message.EventType) is not { } module)
            return;

        var messageId = message.EventId.ToString();
        var source = SourceFor(module);

        if (await inboxGuard.AlreadyProcessedAsync(messageId, source, cancellationToken))
            return;

        var rules = await dbContext.InventoryAlertRules.AsNoTracking()
            .Where(r => r.EventType == message.EventType
                        && r.IsActive
                        && (r.FacilityId == message.FacilityId || r.FacilityId == null))
            .Select(r => new { r.FacilityId, r.RecipientRoleId })
            .ToListAsync(cancellationToken);

        // A facility that has said who to tell overrides the group-wide default rather than adding to
        // it, so one event does not notify both the site and head office by accident.
        var applicable = message.FacilityId is not null && rules.Any(r => r.FacilityId == message.FacilityId)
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
                "Alert {EventType} matched a rule but its role has no active members; nobody was notified.",
                message.EventType);

            return;
        }

        var title = AlertCatalog.TitleFor(message.EventType);
        var body = AlertCatalog.BodyFor(message);
        var category = CategoryFor(module);
        var deepLink = AlertCatalog.DeepLinkFor(message);

        // Someone who switched this category off in Settings → Notifications (HIS-066) is not
        // written to; the rule still stands for everyone else who holds the role.
        var wanted = await NotificationPreferencePolicy.FilterRecipientsAsync(dbContext, recipientIds, category, cancellationToken);

        // The title has a client template; the body is assembled from the event's payload facts and stays English.
        var keys = new NotificationKeys(AlertCatalog.TitleKeyFor(message.EventType));

        foreach (var recipientId in wanted)
        {
            var alertNotification = WorkflowNotification.Create(recipientId, title, body, category, deepLink: deepLink);
            alertNotification.Localize(keys);
            dbContext.WorkflowNotifications.Add(alertNotification);
        }

        await inboxGuard.MarkProcessedAsync(messageId, source, message.EventType, cancellationToken: cancellationToken);

        // The notifications and the inbox mark commit together: a partial save would either notify
        // twice on redelivery or record a delivery that never happened.
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
