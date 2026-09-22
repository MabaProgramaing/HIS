using GreenLand.Domain.Common;

namespace GreenLand.Domain.Entities.Billing;

/// <summary>
/// One person's choice about one alert on one channel (spec §101). Only choices someone made are stored: with no row the
/// default applies -- the in-app channel is on, every other channel is off until it is asked for.
/// </summary>
public sealed class BillingNotificationPreference : AuditableEntity
{
    public Guid AppUserId { get; private set; }

    public string AlertType { get; private set; } = null!;

    public BillingNotificationChannel Channel { get; private set; }

    public bool IsEnabled { get; private set; }

    private BillingNotificationPreference()
    {
    }

    public static BillingNotificationPreference Create(Guid appUserId, string alertType, BillingNotificationChannel channel, bool isEnabled)
    {
        if (appUserId == Guid.Empty)
            throw new ArgumentException("A user is required.", nameof(appUserId));

        if (string.IsNullOrWhiteSpace(alertType))
            throw new ArgumentException("An alert type is required.", nameof(alertType));

        if (!Enum.IsDefined(channel))
            throw new ArgumentOutOfRangeException(nameof(channel), "Unknown channel.");

        return new BillingNotificationPreference { AppUserId = appUserId, AlertType = alertType.Trim(), Channel = channel, IsEnabled = isEnabled };
    }

    public void Set(bool isEnabled) => IsEnabled = isEnabled;

    /// <summary>What applies when a person has made no choice.</summary>
    public static bool DefaultFor(BillingNotificationChannel channel) => channel == BillingNotificationChannel.InApp;
}
