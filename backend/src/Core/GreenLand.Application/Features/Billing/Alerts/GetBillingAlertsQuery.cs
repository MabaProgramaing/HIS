using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.Alerts;

public static class BillingAlertTypes
{
    public const string InvoiceOverdue = "InvoiceOverdue";
    public const string SupplierPaymentDue = "SupplierPaymentDue";
    public const string ChequeDue = "ChequeDue";
    public const string CreditLimitExceeded = "CreditLimitExceeded";
    public const string ApprovalWaiting = "ApprovalWaiting";
    public const string UnpostedInventoryCost = "UnpostedInventoryCost";
}

public static class BillingAlertSeverity
{
    public const string High = "High";
    public const string Medium = "Medium";
}

/// <param name="ReferenceType">What <paramref name="ReferenceId"/> points at, so the screen can link to it.</param>
public sealed record BillingAlertItemDto(string Label, string Detail, decimal? Amount, string ReferenceType, Guid? ReferenceId);

/// <param name="Count">Everything that matches; <paramref name="Items"/> is only the most urgent few.</param>
/// <param name="Amount">Money at stake, where the alert has an amount.</param>
public sealed record BillingAlertDto(
    string Type, string Severity, string Title, string Detail, int Count, decimal? Amount, IReadOnlyList<BillingAlertItemDto> Items);

public sealed record BillingAlertsDto(DateTimeOffset GeneratedAt, int Total, IReadOnlyList<BillingAlertDto> Alerts);

/// <summary>
/// What needs attention in Billing right now (spec §100 Notification Engine, in-app channel). Derived from live
/// data on each request rather than stored, so an alert disappears the moment its cause is dealt with and there is
/// nothing to acknowledge or clean up. Each section is only computed for a caller who could open the underlying
/// records: the feed must not reveal what the screens behind it would refuse.
/// </summary>
public sealed record GetBillingAlertsQuery : IQuery<Result<BillingAlertsDto>>, ISelfScopedRequest;
