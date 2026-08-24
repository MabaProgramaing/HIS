namespace GreenLand.Application.Features.Hr.PayrollComponents.DTOs;

public sealed record PayrollComponentDto(
    Guid Id,
    string Code,
    string Name,
    string? ArabicName,
    string ComponentType,
    string CalculationMethod,
    string? SourceEventType,
    decimal? RateValue,
    int CalculationOrder,
    bool RequiresManualAmountPerRun,
    Guid? FacilityId,
    string? FacilityName,
    string? EmployeeType,
    int? MinJobGradeLevel,
    bool IsActive);
