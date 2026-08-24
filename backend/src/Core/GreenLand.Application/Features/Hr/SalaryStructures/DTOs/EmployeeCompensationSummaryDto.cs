namespace GreenLand.Application.Features.Hr.SalaryStructures.DTOs;

/// <summary>Compa-Ratio (<see cref="CompaRatio"/> = current salary / band midpoint, spec §59-60) is
/// computed here, at read time, never stored -- there is no persisted Compa-Ratio column anywhere in this
/// build.</summary>
public sealed record EmployeeCompensationSummaryDto(
    Guid EmployeeId,
    string EmployeeName,
    decimal CurrentSalary,
    Guid? SalaryBandId,
    decimal? BandMinSalary,
    decimal? BandMidSalary,
    decimal? BandMaxSalary,
    decimal? CompaRatio,
    Guid? CurrentSalaryStepId,
    int? CurrentStepNumber,
    Guid? NextSalaryStepId,
    int? NextStepNumber);
