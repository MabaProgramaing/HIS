namespace GreenLand.Application.Features.Billing.SalesTeams.DTOs;

public sealed record SalesTeamDto(Guid Id, string Code, string Name, bool IsActive);

public sealed record TeamPerformanceDto(
    Guid SalesTeamId,
    string Code,
    string Name,
    Guid FiscalPeriodId,
    int SalespersonCount,
    int InvoiceCount,
    decimal Revenue);
