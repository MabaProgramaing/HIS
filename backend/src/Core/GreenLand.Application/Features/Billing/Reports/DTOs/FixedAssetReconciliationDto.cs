namespace GreenLand.Application.Features.Billing.Reports.DTOs;

public sealed record FixedAssetReconciliationDto(
    IReadOnlyList<AccountReconciliationLineDto> Lines,
    decimal TotalSubledgerBalance,
    decimal TotalGlBalance,
    decimal TotalDifference);
