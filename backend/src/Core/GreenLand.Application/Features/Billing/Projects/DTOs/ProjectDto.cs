namespace GreenLand.Application.Features.Billing.Projects.DTOs;

public sealed record ProjectDto(Guid Id, string Code, string Name, bool IsActive);
