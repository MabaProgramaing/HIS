namespace GreenLand.Application.Features.Hr.SalaryStructures.DTOs;

public sealed record SalaryStepDto(Guid Id, Guid SalaryBandId, int StepNumber, decimal Amount, bool IsActive);
