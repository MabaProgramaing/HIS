namespace GreenLand.Application.Features.Billing.Reports.DTOs;

public sealed record AccountReconciliationLineDto(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    decimal SubledgerBalance,
    decimal GlBalance,
    decimal Difference);

public sealed record ArReconciliationDto(
    IReadOnlyList<AccountReconciliationLineDto> Lines,
    decimal TotalSubledgerBalance,
    decimal TotalGlBalance,
    decimal TotalDifference);
