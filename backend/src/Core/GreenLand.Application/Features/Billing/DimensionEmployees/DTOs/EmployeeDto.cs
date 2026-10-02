namespace GreenLand.Application.Features.Billing.DimensionEmployees.DTOs;

public sealed record EmployeeDto(Guid Id, string Code, string Name, bool IsActive);
