namespace GreenLand.Application.Features.Billing.Reports.DTOs;

public sealed record SupplierAgingLineDto(Guid SupplierId, string SupplierCode, string SupplierName, AgingBucketsDto Buckets);

public sealed record ApAgingReportDto(DateOnly AsOfDate, IReadOnlyList<SupplierAgingLineDto> Lines, AgingBucketsDto Totals);
