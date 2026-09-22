using System.Globalization;
using GreenLand.Application.Features.Billing.Alerts;
using GreenLand.Domain.Entities.Billing;

namespace GreenLand.Application.Features.Billing.Notifications;

public sealed record RenderedNotification(string Title, string Body);

/// <summary>
/// The wording of each Billing notification, in English and Arabic (spec §101 template engine). A template is plain text
/// with <c>{count}</c> and <c>{amount}</c> placeholders, so the same words serve the inbox, email, SMS, WhatsApp and push
/// -- short enough for a text message, with the detail left to the Alerts page.
/// </summary>
public static class NotificationTemplates
{
    private sealed record Template(string EnglishTitle, string EnglishBody, string ArabicTitle, string ArabicBody);

    private static readonly IReadOnlyDictionary<string, Template> Templates = new Dictionary<string, Template>
    {
        [BillingAlertTypes.InvoiceOverdue] = new(
            "Overdue sales invoices", "{count} sales invoice(s) are past their due date, {amount} still owed. See Billing > Alerts.",
            "فواتير مبيعات متأخرة", "{count} فاتورة مبيعات تجاوزت تاريخ استحقاقها، والمبلغ المستحق {amount}. راجع الفوترة > التنبيهات."),
        [BillingAlertTypes.SupplierPaymentDue] = new(
            "Supplier payments due", "{count} supplier invoice(s) are due within a week or overdue, {amount} to pay. See Billing > Alerts.",
            "دفعات موردين مستحقة", "{count} فاتورة مورد مستحقة خلال أسبوع أو متأخرة، والمبلغ المطلوب دفعه {amount}. راجع الفوترة > التنبيهات."),
        [BillingAlertTypes.ChequeDue] = new(
            "Cheques due", "{count} cheque(s) reach their date within a week or are past it, {amount} in total. See Billing > Alerts.",
            "شيكات مستحقة", "{count} شيك يحين موعده خلال أسبوع أو تجاوزه، بإجمالي {amount}. راجع الفوترة > التنبيهات."),
        [BillingAlertTypes.CreditLimitExceeded] = new(
            "Customers over their credit limit", "{count} customer(s) owe more than their credit limit, {amount} over in total. See Billing > Alerts.",
            "عملاء تجاوزوا حد الائتمان", "{count} عميل تجاوز حد الائتمان، بمقدار إجمالي {amount}. راجع الفوترة > التنبيهات."),
        [BillingAlertTypes.ApprovalWaiting] = new(
            "Journal entries waiting for approval", "{count} journal entr(ies) are waiting for your approval. See Billing > Alerts.",
            "قيود يومية بانتظار الموافقة", "{count} قيد يومية بانتظار موافقتك. راجع الفوترة > التنبيهات."),
        [BillingAlertTypes.UnpostedInventoryCost] = new(
            "Stock movements missing from the ledger", "{count} stock movement(s) never reached the general ledger. See Billing > Alerts.",
            "حركات مخزون غير مسجلة في دفتر الأستاذ", "{count} حركة مخزون لم تصل إلى دفتر الأستاذ العام. راجع الفوترة > التنبيهات."),
    };

    /// <summary>Every alert type there is wording for.</summary>
    public static IReadOnlyCollection<string> AlertTypes => Templates.Keys.ToList();

    public static RenderedNotification Render(BillingAlertDto alert, string language)
    {
        if (!Templates.TryGetValue(alert.Type, out var template))
            return new RenderedNotification(alert.Title, alert.Detail);

        var arabic = language == BillingNotificationProfile.Arabic;

        return new RenderedNotification(
            arabic ? template.ArabicTitle : template.EnglishTitle,
            Fill(arabic ? template.ArabicBody : template.EnglishBody, alert));
    }

    public static string Fill(string template, BillingAlertDto alert) =>
        template
            .Replace("{count}", alert.Count.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{amount}", (alert.Amount ?? 0m).ToString("N2", CultureInfo.InvariantCulture), StringComparison.Ordinal);
}
