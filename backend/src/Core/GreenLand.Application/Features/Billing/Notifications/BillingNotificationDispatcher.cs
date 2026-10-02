using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Billing.Alerts;
using GreenLand.Domain.Entities.Billing;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Notifications;

public sealed record NotificationRunResult(int UsersConsidered, int Created, int Delivered, int Failed, int NotConfigured, int NoAddress);

/// <summary>
/// The Billing Notification Engine (spec §100-101): works out what needs attention for each person who could be told,
/// and delivers it on the channels they chose. Runs on a schedule and on demand.
///
/// <list type="bullet">
/// <item>Each person is told only about alerts their permissions let them see, computed once per distinct set of permissions.</item>
/// <item>A person is told about the same alert at most once a day per channel, and the inbox does not pile up: while an
/// earlier in-app notification about the same alert is unread, no new one is added.</item>
/// <item>The in-app channel is on unless switched off; every other channel is off until asked for.</item>
/// <item>A channel that cannot deliver -- no provider, no address, a failure -- leaves a record saying why; it never blocks the others.</item>
/// </list>
/// </summary>
public sealed class BillingNotificationDispatcher(
    IApplicationDbContext dbContext, BillingAlertsBuilder alertsBuilder, BillingNotificationSender sender, IDateTimeProvider dateTimeProvider)
{
    public async Task<NotificationRunResult> RunAsync(CancellationToken cancellationToken = default)
    {
        var now = dateTimeProvider.UtcNow;
        var dayKey = now.UtcDateTime.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);

        var users = await dbContext.AppUsers.Include("Roles.Permissions").Where(u => u.IsActive).ToListAsync(cancellationToken);

        var preferences = await dbContext.BillingNotificationPreferences.AsNoTracking().ToListAsync(cancellationToken);
        var languages = await dbContext.BillingNotificationProfiles.AsNoTracking().ToDictionaryAsync(p => p.AppUserId, p => p.Language, cancellationToken);

        var sentToday = (await dbContext.BillingNotifications.AsNoTracking()
                .Where(n => n.DedupeKey.EndsWith(dayKey))
                .Select(n => new { n.AppUserId, n.Channel, n.DedupeKey })
                .ToListAsync(cancellationToken))
            .Select(n => (n.AppUserId, n.Channel, n.DedupeKey))
            .ToHashSet();

        var unreadInApp = (await dbContext.BillingNotifications.AsNoTracking()
                .Where(n => n.Channel == BillingNotificationChannel.InApp && n.ReadAt == null)
                .Select(n => new { n.AppUserId, n.AlertType })
                .ToListAsync(cancellationToken))
            .Select(n => (n.AppUserId, n.AlertType))
            .ToHashSet();

        // Alerts depend only on which alert permissions a person holds, so work them out once per distinct set.
        var alertsByPermissionSet = new Dictionary<string, IReadOnlyList<BillingAlertDto>>();

        int created = 0, delivered = 0, failed = 0, notConfigured = 0, noAddress = 0, considered = 0;

        foreach (var user in users)
        {
            var held = user.EffectivePermissionCodes.ToHashSet(StringComparer.Ordinal);
            var relevant = BillingAlertsBuilder.AlertPermissions.Where(held.Contains).OrderBy(p => p, StringComparer.Ordinal).ToList();

            if (relevant.Count == 0)
                continue;

            considered++;

            var setKey = string.Join('|', relevant);

            if (!alertsByPermissionSet.TryGetValue(setKey, out var alerts))
            {
                alerts = await alertsBuilder.BuildAsync(held.Contains, now, cancellationToken);
                alertsByPermissionSet[setKey] = alerts;
            }

            var chosen = preferences.Where(p => p.AppUserId == user.Id).ToDictionary(p => (p.AlertType, p.Channel), p => p.IsEnabled);
            var language = languages.GetValueOrDefault(user.Id, BillingNotificationProfile.English);

            foreach (var alert in alerts)
            {
                var text = NotificationTemplates.Render(alert, language);
                var dedupeKey = $"{alert.Type}:{dayKey}";

                foreach (var channel in Enum.GetValues<BillingNotificationChannel>())
                {
                    var enabled = chosen.TryGetValue((alert.Type, channel), out var explicitChoice)
                        ? explicitChoice
                        : BillingNotificationPreference.DefaultFor(channel);

                    if (!enabled || sentToday.Contains((user.Id, channel, dedupeKey)))
                        continue;

                    if (channel == BillingNotificationChannel.InApp && unreadInApp.Contains((user.Id, alert.Type)))
                        continue;

                    var notification = BillingNotification.Create(
                        user.Id, channel, alert.Type, alert.Severity, text.Title, text.Body, dedupeKey, now);

                    var outcome = await sender.SendAsync(channel, user, text.Title, text.Body, cancellationToken);
                    notification.Record(outcome.Status, outcome.Detail);

                    dbContext.BillingNotifications.Add(notification);
                    sentToday.Add((user.Id, channel, dedupeKey));

                    if (channel == BillingNotificationChannel.InApp)
                        unreadInApp.Add((user.Id, alert.Type));

                    created++;

                    switch (outcome.Status)
                    {
                        case BillingNotificationStatus.Delivered: delivered++; break;
                        case BillingNotificationStatus.Failed: failed++; break;
                        case BillingNotificationStatus.NotConfigured: notConfigured++; break;
                        default: noAddress++; break;
                    }
                }
            }
        }

        if (created > 0)
            await dbContext.SaveChangesAsync(cancellationToken);

        return new NotificationRunResult(considered, created, delivered, failed, notConfigured, noAddress);
    }
}
