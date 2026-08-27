namespace GreenLand.Application.Features.Billing.Reports.DTOs;

/// <summary>Shared by AR and AP Aging (spec §13 Credit Management / §14 Supplier aging): how much of
/// an outstanding balance falls into each age bracket relative to a report's "as of" date, bucketed
/// by days past the invoice's due date (<c>InvoiceDate + PaymentTermsDays</c>) -- not yet due at all
/// falls into <see cref="Current"/>.</summary>
public sealed record AgingBucketsDto(
    decimal Current,
    decimal Days1To30,
    decimal Days31To60,
    decimal Days61To90,
    decimal Over90,
    decimal Total);
