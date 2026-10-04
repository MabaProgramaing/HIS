namespace GreenLand.Application.Features.Billing.Companies.DTOs;

public sealed record CompanyDto(Guid Id, string Code, string Name, bool IsActive, string? ReportingCurrencyCode);
