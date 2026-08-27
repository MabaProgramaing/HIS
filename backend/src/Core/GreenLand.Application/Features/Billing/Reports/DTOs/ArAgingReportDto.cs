namespace GreenLand.Application.Features.Billing.Reports.DTOs;

public sealed record CustomerAgingLineDto(Guid CustomerId, string CustomerCode, string CustomerName, AgingBucketsDto Buckets);

public sealed record ArAgingReportDto(DateOnly AsOfDate, IReadOnlyList<CustomerAgingLineDto> Lines, AgingBucketsDto Totals);
