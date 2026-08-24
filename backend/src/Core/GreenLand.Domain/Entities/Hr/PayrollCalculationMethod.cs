namespace GreenLand.Domain.Entities.Hr;

/// <summary>The honest, fixed-field translation of spec §53's calculation-method list (Fixed/Percentage/
/// Hours-based/Attendance-based/Shift-based/Overtime-based) -- no generic formula/expression grammar,
/// matching every other "engine" in this build. <see cref="PayrollComponent.RateValue"/> is interpreted
/// differently per method: a flat currency amount, a percentage, or a currency-per-minute/day rate.</summary>
public enum PayrollCalculationMethod
{
    FixedAmount = 1,
    PercentageOfBasicSalary = 2,
    PercentageOfGrossEarnings = 3,
    OvertimeHoursRate = 4,
    LateMinutesRate = 5,
    UnpaidLeaveDaysRate = 6,
    NightMinutesRate = 7,
    WeekendMinutesRate = 8,
    HolidayMinutesRate = 9,
    SourceEventAmount = 10
}
