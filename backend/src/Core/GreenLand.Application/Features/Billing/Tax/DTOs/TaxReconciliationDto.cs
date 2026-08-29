using GreenLand.Application.Features.Billing.Reports.DTOs;

namespace GreenLand.Application.Features.Billing.Tax.DTOs;

public sealed record TaxReconciliationDto(
    IReadOnlyList<AccountReconciliationLineDto> Lines,
    decimal TotalSubledgerBalance,
    decimal TotalGlBalance,
    decimal TotalDifference);
