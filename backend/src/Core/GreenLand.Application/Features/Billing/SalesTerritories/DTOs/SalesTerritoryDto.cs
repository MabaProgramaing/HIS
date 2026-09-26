namespace GreenLand.Application.Features.Billing.SalesTerritories.DTOs;

public sealed record SalesTerritoryDto(Guid Id, string Code, string Name, bool IsActive);

public sealed record TerritoryPerformanceDto(
    Guid SalesTerritoryId,
    string Code,
    string Name,
    Guid FiscalPeriodId,
    int SalespersonCount,
    int InvoiceCount,
    decimal Revenue);
