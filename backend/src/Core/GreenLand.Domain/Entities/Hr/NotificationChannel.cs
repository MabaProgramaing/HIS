namespace GreenLand.Domain.Entities.Hr;

/// <summary>
/// The spec §102 channel catalog. Only <see cref="InApp"/> and <see cref="Email"/> are real, wired
/// channels in this pass -- an in-app notification's "delivery" IS the <see cref="Notification"/> row
/// existing, and Email goes out through the already-integrated SMTP sender
/// (<c>GreenLand.Application.Common.Interfaces.IEmailService</c>). <see cref="Sms"/>, <see cref="Push"/>,
/// and <see cref="WhatsApp"/> are declared here for completeness against the spec's full channel list, but
/// NO gateway is integrated for any of them, and NO code path in this codebase ever creates a
/// <see cref="Notification"/> with one of these values -- <see cref="Notification.Create"/> throws if
/// asked to. This is an honest scope boundary, not a bug: wiring an SMS/push/WhatsApp gateway is real
/// infrastructure work (provider contract, credentials, delivery receipts) nobody has asked for yet.
/// </summary>
public enum NotificationChannel
{
    InApp = 1,
    Email = 2,
    Sms = 3,
    Push = 4,
    WhatsApp = 5
}
