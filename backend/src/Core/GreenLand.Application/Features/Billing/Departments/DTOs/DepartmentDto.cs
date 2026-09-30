namespace GreenLand.Application.Features.Billing.Departments.DTOs;

public sealed record DepartmentDto(Guid Id, string Code, string Name, bool IsActive);
