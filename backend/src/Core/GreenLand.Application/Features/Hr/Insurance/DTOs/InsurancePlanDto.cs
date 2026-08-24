namespace GreenLand.Application.Features.Hr.Insurance.DTOs;

public sealed record InsurancePlanDto(
    Guid Id, Guid InsuranceProviderId, string ProviderName, string Code, string Name, string CoverageType,
    decimal DefaultEmployeeContribution, decimal DefaultEmployerContribution, string? CoverageDetails, bool IsActive);
