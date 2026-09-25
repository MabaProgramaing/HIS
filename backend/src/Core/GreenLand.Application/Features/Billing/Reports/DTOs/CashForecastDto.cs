namespace GreenLand.Application.Features.Billing.Reports.DTOs;

public sealed record BankAccountPositionDto(Guid BankAccountId, string Code, string Name, decimal BookBalance);

/// <summary>Same bucket shape as <see cref="AgingBucketsDto"/>, but forward-looking from
/// <c>AsOfDate</c> instead of backward from a due date -- "Overdue" is already past due (the mirror
/// of AR/AP Aging's own overdue buckets), the rest bucket by how many days remain until due.</summary>
public sealed record CashForecastBucketDto(decimal Overdue, decimal Due0To30, decimal Due31To60, decimal Due61To90, decimal DueOver90, decimal Total);

/// <summary>Running projected cash position -- current position plus every scheduled receipt minus
/// every scheduled payment due within each horizon, cumulative. Deliberately stops at 90 days, the
/// same practical horizon AR/AP Aging's own bucket ceiling uses; anything in <c>DueOver90</c> is too
/// far out to forecast reliably here.</summary>
public sealed record ProjectedCashPositionDto(decimal After30Days, decimal After60Days, decimal After90Days);

/// <summary>The cash position, bank positions and projection are null/empty for a caller without View Bank
/// Balance (spec §61); the scheduled receipts and payments come from invoices and stay visible.</summary>
public sealed record CashForecastDto(
    DateOnly AsOfDate,
    decimal? CurrentCashPosition,
    IReadOnlyList<BankAccountPositionDto> BankPositions,
    CashForecastBucketDto ScheduledReceipts,
    CashForecastBucketDto ScheduledPayments,
    CashForecastBucketDto NetCashFlow,
    ProjectedCashPositionDto? Projected);
