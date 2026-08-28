namespace GreenLand.Application.Features.Billing.Reports.DTOs;

/// <summary>Mirrors <see cref="ArReconciliationDto"/> for the AP side, reusing the same
/// <see cref="AccountReconciliationLineDto"/> shape.</summary>
public sealed record ApReconciliationDto(
    IReadOnlyList<AccountReconciliationLineDto> Lines,
    decimal TotalSubledgerBalance,
    decimal TotalGlBalance,
    decimal TotalDifference);
