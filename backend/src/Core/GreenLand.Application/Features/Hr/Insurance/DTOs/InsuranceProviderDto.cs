namespace GreenLand.Application.Features.Hr.Insurance.DTOs;

public sealed record InsuranceProviderDto(Guid Id, string Code, string Name, string? ContactInfo, bool IsActive);
