namespace GreenLand.Application.Features.Billing.Salespeople.DTOs;

public sealed record SalesTargetDto(Guid Id, Guid SalespersonId, Guid FiscalPeriodId, string FiscalPeriodName, decimal TargetAmount);

public sealed record TargetAchievementDto(
    Guid SalespersonId,
    string Code,
    string Name,
    Guid FiscalPeriodId,
    decimal TargetAmount,
    decimal ActualRevenue,
    decimal Variance,
    decimal AchievementPercentage);
