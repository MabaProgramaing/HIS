using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Billing;
using GreenLand.Domain.Entities.Shared;

namespace GreenLand.Application.Features.Billing.Notifications;

/// <summary>
/// A text-message style delivery service (spec §101). The engine, the preferences and the wording all exist without one;
/// what an SMS, WhatsApp or push provider adds is only the final hop, and needs an account the business has to open. Until
/// one is registered, the unconfigured default below says so plainly instead of pretending to send.
/// </summary>
public interface IMessageProvider
{
    bool IsConfigured { get; }

    /// <param name="recipient">A phone number for SMS and WhatsApp; the user id for push.</param>
    Task SendAsync(string recipient, string title, string body, CancellationToken cancellationToken);
}

public interface ISmsProvider : IMessageProvider;

public interface IWhatsAppProvider : IMessageProvider;

public interface IPushProvider : IMessageProvider;

internal abstract class UnconfiguredProvider : IMessageProvider
{
    public bool IsConfigured => false;

    public Task SendAsync(string recipient, string title, string body, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No provider is configured for this channel.");
}

internal sealed class UnconfiguredSmsProvider : UnconfiguredProvider, ISmsProvider;

internal sealed class UnconfiguredWhatsAppProvider : UnconfiguredProvider, IWhatsAppProvider;

internal sealed class UnconfiguredPushProvider : UnconfiguredProvider, IPushProvider;

public sealed record ChannelOutcome(BillingNotificationStatus Status, string? Detail)
{
    public static ChannelOutcome Delivered { get; } = new(BillingNotificationStatus.Delivered, null);
}

/// <summary>Turns a rendered notification into a delivery on one channel, and reports what happened -- never throws.</summary>
public sealed class BillingNotificationSender(
    IEmailService emailService, ISmsProvider smsProvider, IWhatsAppProvider whatsAppProvider, IPushProvider pushProvider)
{
    /// <summary>Whether a channel can deliver on this server. In-app always can; email goes through the mail service.</summary>
    public bool IsAvailable(BillingNotificationChannel channel) => channel switch
    {
        BillingNotificationChannel.InApp or BillingNotificationChannel.Email => true,
        BillingNotificationChannel.Sms => smsProvider.IsConfigured,
        BillingNotificationChannel.WhatsApp => whatsAppProvider.IsConfigured,
        BillingNotificationChannel.Push => pushProvider.IsConfigured,
        _ => false,
    };

    public async Task<ChannelOutcome> SendAsync(
        BillingNotificationChannel channel, AppUser user, string title, string body, CancellationToken cancellationToken)
    {
        if (channel == BillingNotificationChannel.InApp)
            return ChannelOutcome.Delivered;

        if (!IsAvailable(channel))
            return new ChannelOutcome(BillingNotificationStatus.NotConfigured, $"No {Describe(channel)} provider is configured on this server.");

        var recipient = channel switch
        {
            BillingNotificationChannel.Email => user.ContactInfo?.Email,
            BillingNotificationChannel.Sms or BillingNotificationChannel.WhatsApp => user.ContactInfo?.PhoneNumber,
            _ => user.Id.ToString(),
        };

        if (string.IsNullOrWhiteSpace(recipient))
            return new ChannelOutcome(BillingNotificationStatus.NoAddress, $"The user has no {(channel == BillingNotificationChannel.Email ? "email address" : "phone number")} on file.");

        try
        {
            switch (channel)
            {
                case BillingNotificationChannel.Email:
                    await emailService.SendAsync(recipient, title, HtmlBody(title, body), cancellationToken);
                    break;
                case BillingNotificationChannel.Sms:
                    await smsProvider.SendAsync(recipient, title, body, cancellationToken);
                    break;
                case BillingNotificationChannel.WhatsApp:
                    await whatsAppProvider.SendAsync(recipient, title, body, cancellationToken);
                    break;
                default:
                    await pushProvider.SendAsync(recipient, title, body, cancellationToken);
                    break;
            }

            return ChannelOutcome.Delivered;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return new ChannelOutcome(BillingNotificationStatus.Failed, $"The {Describe(channel)} service failed ({exception.GetType().Name}).");
        }
    }

    private static string Describe(BillingNotificationChannel channel) => channel switch
    {
        BillingNotificationChannel.Sms => "SMS",
        BillingNotificationChannel.WhatsApp => "WhatsApp",
        BillingNotificationChannel.Push => "push",
        BillingNotificationChannel.Email => "email",
        _ => "in-app",
    };

    private static string HtmlBody(string title, string body) =>
        $"<h3>{System.Net.WebUtility.HtmlEncode(title)}</h3><p>{System.Net.WebUtility.HtmlEncode(body)}</p>";
}
