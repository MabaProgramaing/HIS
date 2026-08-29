namespace GreenLand.Application.Features.Billing.Salespeople.DTOs;

public sealed record SalespersonDto(
    Guid Id,
    string Code,
    string Name,
    string? Email,
    decimal CommissionPercentage,
    Guid? SalesTerritoryId,
    string? SalesTerritoryCode,
    Guid? SalesTeamId,
    string? SalesTeamCode,
    bool IsActive);

public sealed record SalespersonPerformanceDto(
    Guid SalespersonId,
    string Code,
    string Name,
    Guid FiscalPeriodId,
    int InvoiceCount,
    decimal Revenue,
    decimal CommissionPercentage,
    decimal Commission);
