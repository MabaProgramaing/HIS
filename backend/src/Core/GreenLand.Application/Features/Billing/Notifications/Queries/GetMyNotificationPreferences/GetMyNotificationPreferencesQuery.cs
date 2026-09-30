using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Notifications.Queries.GetMyNotificationPreferences;

/// <param name="Available">Whether this server can deliver on the channel; SMS, WhatsApp and push need a provider to be set up.</param>
public sealed record NotificationChannelDto(string Channel, bool Available);

/// <param name="Enabled">Per channel: the caller's choice, or the default where they made none.</param>
public sealed record NotificationAlertPreferenceDto(string AlertType, string Title, IReadOnlyDictionary<string, bool> Enabled);

public sealed record MyNotificationPreferencesDto(
    string Language, IReadOnlyList<NotificationChannelDto> Channels, IReadOnlyList<NotificationAlertPreferenceDto> Alerts);

/// <summary>Only the alert types the caller's permissions let them see are offered.</summary>
public sealed record GetMyNotificationPreferencesQuery : IQuery<Result<MyNotificationPreferencesDto>>, ISelfScopedRequest;
