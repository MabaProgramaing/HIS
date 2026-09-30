using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Notifications.Commands.SetMyNotificationPreferences;

public sealed record NotificationPreferenceInput(string AlertType, BillingNotificationChannel Channel, bool IsEnabled);

/// <summary>Sets the caller's own choices. Open to anyone signed in: it only ever touches the caller's own row.</summary>
public sealed record SetMyNotificationPreferencesCommand(IReadOnlyList<NotificationPreferenceInput> Preferences, string? Language)
    : ICommand<Result>, ISelfScopedRequest;
