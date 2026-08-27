namespace GreenLand.Application.Features.Hr.Offboarding.DTOs;

/// <summary>One leave type's encashment contribution to a <see cref="FinalSettlementResultDto"/>.</summary>
public sealed record LeaveEncashmentLineDto(Guid LeaveTypeId, string LeaveTypeName, decimal Days, decimal Amount);

/// <summary>
/// The Final Settlement computation (spec §99). Returned by both the read-only preview query and the
/// command that actually creates the <see cref="GreenLand.Domain.Entities.Hr.PayrollRun"/> from it, the same
/// "compute once, reuse for report and action" split <c>WorkforceCostingCalculator</c> established.
/// </summary>
public sealed record FinalSettlementResultDto(
    Guid EmployeeId,
    DateOnly LastWorkingDate,
    decimal BaseSalary,
    decimal DailyRate,
    int CalendarDaysInRatePeriod,
    DateOnly PaidThroughDate,
    decimal OutstandingSalary,
    decimal LeaveEncashment,
    IReadOnlyList<LeaveEncashmentLineDto> LeaveEncashmentLines,
    decimal Overtime,
    decimal Bonuses,
    decimal Allowances,
    int CompletedYearsOfService,
    decimal EndOfServiceBenefit,
    string EndOfServiceFormulaNote,
    decimal Loans,
    decimal Deductions,
    decimal? AssetLiabilities,
    string AssetLiabilitiesNote,
    decimal FinalNetPayment);
