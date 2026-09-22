using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Alerts;
using GreenLand.Domain.Entities.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Billing.Notifications.Queries.GetMyNotificationPreferences;

public sealed class GetMyNotificationPreferencesQueryHandler(
    IApplicationDbContext dbContext, ICurrentUserService currentUser, BillingNotificationSender sender)
    : IRequestHandler<GetMyNotificationPreferencesQuery, Result<MyNotificationPreferencesDto>>
{
    public async Task<Result<MyNotificationPreferencesDto>> Handle(GetMyNotificationPreferencesQuery request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;

        var chosen = userId is null
            ? []
            : await dbContext.BillingNotificationPreferences.AsNoTracking()
                .Where(p => p.AppUserId == userId).ToDictionaryAsync(p => (p.AlertType, p.Channel), p => p.IsEnabled, cancellationToken);

        var language = userId is null
            ? BillingNotificationProfile.English
            : await dbContext.BillingNotificationProfiles.AsNoTracking()
                .Where(p => p.AppUserId == userId).Select(p => p.Language).FirstOrDefaultAsync(cancellationToken) ?? BillingNotificationProfile.English;

        var channels = Enum.GetValues<BillingNotificationChannel>();

        var alerts = NotificationTemplates.AlertTypes
            .Where(type => BillingAlertsBuilder.PermissionForAlertType.TryGetValue(type, out var permission) && currentUser.HasPermission(permission))
            .OrderBy(type => type, StringComparer.Ordinal)
            .Select(type => new NotificationAlertPreferenceDto(
                type,
                NotificationTemplates.Render(new BillingAlertDto(type, BillingAlertSeverity.Medium, string.Empty, string.Empty, 0, null, []), language).Title,
                channels.ToDictionary(
                    channel => channel.ToString(),
                    channel => chosen.TryGetValue((type, channel), out var isEnabled) ? isEnabled : BillingNotificationPreference.DefaultFor(channel))))
            .ToList();

        return Result.Success(new MyNotificationPreferencesDto(
            language, channels.Select(c => new NotificationChannelDto(c.ToString(), sender.IsAvailable(c))).ToList(), alerts));
    }
}
