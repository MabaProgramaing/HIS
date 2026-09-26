namespace GreenLand.Application.Features.Billing.Salespeople.DTOs;

public sealed record CommissionRuleDto(Guid Id, Guid SalespersonId, decimal MinimumRevenue, decimal CommissionPercentage);
