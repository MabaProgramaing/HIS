using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.Payslips.Specifications;
using GreenLand.Domain.Entities.Hr;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollRuns;

/// <summary>
/// The Application-layer half of the Payroll Formula Engine (spec §53) -- a plain static helper, matching
/// this build's "callable engine, not a background job" precedent (<c>AttendanceRecalculationRunner</c>/
/// <c>RosterConflictDetector</c>/<c>AbsenceReconciliationRunner</c>). Reads every real input a prior phase
/// already computed -- <see cref="AttendanceRecord"/>'s classified minutes (Phase 5), <see cref="OvertimeRequest"/>'s
/// validated minutes and <see cref="CallBackEvent"/>/<see cref="OnCallActivation"/>'s real amounts (Phase 6),
/// unpaid <see cref="LeaveRequest"/> days (Phase 7) -- and builds one <see cref="Payslip"/> +
/// <see cref="PayslipLine"/> set per employee. Deliberately reads every input into memory in one batch of
/// queries per employee before writing anything, so it never needs to read its own unsaved write back
/// through the DbContext (the exact gotcha already fixed twice, in Phase 5 punch ingestion and Phase 7 leave
/// approval).
///
/// Only pays <see cref="OvertimeRequest"/> rows already <see cref="OvertimeStatus.Validated"/> -- an
/// unvalidated overtime request is a payroll *exception*, not silently-paid overtime, since Phase 6 built
/// the Validate step specifically so payroll would have an authorized number. <see cref="PayrollSourceEventType.LeaveEncashment"/>
/// is deliberately never auto-computed here (see <c>AddManualPayslipLineCommand</c>) -- unlike a call-back or
/// on-call event, "how many days to encash this run" has no natural period-based trigger; it is always a
/// discrete, HR-specified amount.
/// </summary>
public static class PayrollCalculationRunner
{
    public sealed record EmployeeCalculationResult(bool Success, string? ExceptionMessage);

    public static async Task<EmployeeCalculationResult> CalculateForEmployeeAsync(
        IUnitOfWork unitOfWork, IApplicationDbContext dbContext, PayrollRun run, Guid employeeId, CancellationToken cancellationToken)
    {
        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(employeeId, cancellationToken);

        if (employee is null)
            return new EmployeeCalculationResult(false, $"Employee '{employeeId}' was not found.");

        var activeContract = await dbContext.EmploymentContracts.AsNoTracking()
            .Where(c => c.EmployeeId == employeeId && c.Status == ContractStatus.Active)
            .OrderByDescending(c => c.StartDate)
            .FirstOrDefaultAsync(cancellationToken);

        if (activeContract?.BaseSalary is null)
            return new EmployeeCalculationResult(false, $"{employee.Name.FirstName} {employee.Name.LastName} has no active contract with a base salary.");

        var baseSalary = activeContract.BaseSalary.Value;

        var position = await unitOfWork.Repository<Position>().GetByIdAsync(employee.CurrentPositionId, cancellationToken);
        var facilityId = position?.FacilityId;
        int? jobGradeLevel = null;

        if (position?.JobGradeId is not null)
        {
            var jobGrade = await unitOfWork.Repository<JobGrade>().GetByIdAsync(position.JobGradeId.Value, cancellationToken);
            jobGradeLevel = jobGrade?.Level;
        }

        var components = await dbContext.PayrollComponents.AsNoTracking()
            .Where(c => c.IsActive)
            .Where(c => c.FacilityId == null || c.FacilityId == facilityId)
            .Where(c => c.EmployeeType == null || c.EmployeeType == employee.EmployeeType)
            .Where(c => c.MinJobGradeLevel == null || (jobGradeLevel != null && jobGradeLevel >= c.MinJobGradeLevel))
            .OrderBy(c => c.CalculationOrder)
            .ToListAsync(cancellationToken);

        var periodStart = run.PayPeriodStart;
        var periodEnd = run.PayPeriodEnd;

        var validatedOvertimeMinutes = await dbContext.OvertimeRequests.AsNoTracking()
            .Where(o => o.EmployeeId == employeeId && o.Status == OvertimeStatus.Validated && o.OvertimeDate >= periodStart && o.OvertimeDate <= periodEnd)
            .SumAsync(o => (int?)o.ValidatedActualMinutes, cancellationToken) ?? 0;

        var unvalidatedOvertimeCount = await dbContext.OvertimeRequests.AsNoTracking()
            .CountAsync(o => o.EmployeeId == employeeId && o.Status == OvertimeStatus.Approved && o.OvertimeDate >= periodStart && o.OvertimeDate <= periodEnd, cancellationToken);

        var attendanceRecords = await dbContext.AttendanceRecords.AsNoTracking()
            .Where(a => a.EmployeeId == employeeId && a.AttendanceDate >= periodStart && a.AttendanceDate <= periodEnd)
            .ToListAsync(cancellationToken);

        var lateMinutes = attendanceRecords.Sum(a => a.LateMinutes);
        var nightMinutes = attendanceRecords.Sum(a => a.NightMinutes);
        var weekendMinutes = attendanceRecords.Sum(a => a.WeekendMinutes);
        var holidayMinutes = attendanceRecords.Sum(a => a.HolidayMinutes);

        var unpaidLeaveRequests = await (
            from l in dbContext.LeaveRequests.AsNoTracking()
            join lt in dbContext.LeaveTypes.AsNoTracking() on l.LeaveTypeId equals lt.Id
            where l.EmployeeId == employeeId && l.Status == LeaveRequestStatus.Approved && !lt.IsPaid
                && l.StartDate <= periodEnd && l.StartDate >= periodStart
            select l.TotalDays)
            .ToListAsync(cancellationToken);

        var unpaidLeaveDays = unpaidLeaveRequests.Sum();
        var calendarDaysInPeriod = periodEnd.DayNumber - periodStart.DayNumber + 1;

        var callBackCompensation = await dbContext.CallBackEvents.AsNoTracking()
            .Where(c => c.EmployeeId == employeeId && c.Status == CallBackStatus.Approved
                && DateOnly.FromDateTime(c.CallTime.UtcDateTime) >= periodStart && DateOnly.FromDateTime(c.CallTime.UtcDateTime) <= periodEnd)
            .SumAsync(c => (decimal?)(c.Compensation ?? 0m), cancellationToken) ?? 0m;

        var onCallAllowance = await (
            from a in dbContext.OnCallActivations.AsNoTracking()
            join s in dbContext.OnCallAssignments.AsNoTracking() on a.OnCallAssignmentId equals s.Id
            where s.EmployeeId == employeeId && DateOnly.FromDateTime(a.CallTime.UtcDateTime) >= periodStart && DateOnly.FromDateTime(a.CallTime.UtcDateTime) <= periodEnd
            select a.Allowance ?? 0m)
            .SumAsync(cancellationToken);

        var lines = new List<(PayrollComponent? Component, string CodeSnapshot, string NameSnapshot, PayrollComponentType Type, decimal Amount)>();

        // The synthetic "Basic Salary" line every payslip gets -- sourced from the contract, not the
        // catalog, so there is no PayrollComponent row to reference. Counted first so a
        // PercentageOfGrossEarnings component (e.g. a "10% of gross" allowance) sees it, matching what
        // "gross earnings" honestly means.
        lines.Add((null, "BASIC", "Basic Salary", PayrollComponentType.Earning, baseSalary));
        decimal grossEarningsSoFar = baseSalary;

        foreach (var component in components)
        {
            decimal amount;

            switch (component.CalculationMethod)
            {
                case PayrollCalculationMethod.FixedAmount:
                    if (component.RequiresManualAmountPerRun || component.RateValue is null)
                        continue;
                    amount = component.RateValue.Value;
                    break;

                case PayrollCalculationMethod.PercentageOfBasicSalary:
                    amount = baseSalary * (component.RateValue ?? 0) / 100m;
                    break;

                case PayrollCalculationMethod.PercentageOfGrossEarnings:
                    amount = grossEarningsSoFar * (component.RateValue ?? 0) / 100m;
                    break;

                case PayrollCalculationMethod.OvertimeHoursRate:
                    amount = (component.RateValue ?? 0) * validatedOvertimeMinutes / 60m;
                    break;

                case PayrollCalculationMethod.LateMinutesRate:
                    amount = (component.RateValue ?? 0) * lateMinutes;
                    break;

                case PayrollCalculationMethod.UnpaidLeaveDaysRate:
                    amount = calendarDaysInPeriod > 0 ? baseSalary / calendarDaysInPeriod * unpaidLeaveDays : 0;
                    break;

                case PayrollCalculationMethod.NightMinutesRate:
                    amount = (component.RateValue ?? 0) * nightMinutes;
                    break;

                case PayrollCalculationMethod.WeekendMinutesRate:
                    amount = (component.RateValue ?? 0) * weekendMinutes;
                    break;

                case PayrollCalculationMethod.HolidayMinutesRate:
                    amount = (component.RateValue ?? 0) * holidayMinutes;
                    break;

                case PayrollCalculationMethod.SourceEventAmount:
                    amount = component.SourceEventType switch
                    {
                        PayrollSourceEventType.CallBackCompensation => callBackCompensation,
                        PayrollSourceEventType.OnCallAllowance => onCallAllowance,
                        _ => 0m
                    };
                    if (component.SourceEventType == PayrollSourceEventType.LeaveEncashment)
                        continue;
                    break;

                default:
                    continue;
            }

            amount = Math.Round(amount, 2, MidpointRounding.AwayFromZero);

            if (amount == 0)
                continue;

            lines.Add((component, component.Code, component.Name, component.ComponentType, amount));

            if (component.ComponentType == PayrollComponentType.Earning)
                grossEarningsSoFar += amount;
        }

        var payslipRepository = unitOfWork.Repository<Payslip>();
        var existingPayslip = await payslipRepository.FirstOrDefaultAsync(
            new PayslipByRunAndEmployeeSpec(run.Id, employeeId), cancellationToken);

        Payslip payslip;
        var isNewPayslip = existingPayslip is null;

        if (isNewPayslip)
        {
            payslip = Payslip.Create(run.Id, employeeId, employee.CurrentPositionId, baseSalary);
            await payslipRepository.AddAsync(payslip, cancellationToken);
        }
        else
        {
            if (existingPayslip.Status != PayslipStatus.Calculated)
                return new EmployeeCalculationResult(false, $"Payslip for {employee.Name.FirstName} {employee.Name.LastName} is no longer editable.");

            payslip = existingPayslip;

            var existingLines = await unitOfWork.Repository<PayslipLine>().ListAsync(
                new PayslipLinesByPayslipSpec(payslip.Id), cancellationToken);

            foreach (var existingLine in existingLines)
                await unitOfWork.Repository<PayslipLine>().SoftDeleteAsync(existingLine.Id, cancellationToken);
        }

        var lineRepository = unitOfWork.Repository<PayslipLine>();
        decimal gross = 0;
        decimal deductions = 0;
        decimal employerContributions = 0;

        foreach (var (component, codeSnapshot, nameSnapshot, componentType, amount) in lines)
        {
            var line = PayslipLine.Create(payslip.Id, component?.Id, codeSnapshot, nameSnapshot, componentType, amount);
            await lineRepository.AddAsync(line, cancellationToken);

            switch (componentType)
            {
                case PayrollComponentType.Earning:
                    gross += amount;
                    break;
                case PayrollComponentType.Deduction:
                    deductions += amount;
                    break;
                case PayrollComponentType.EmployerContribution:
                    employerContributions += amount;
                    break;
            }
        }

        payslip.Recalculate(gross, deductions, employerContributions);

        if (!isNewPayslip)
            payslipRepository.Update(payslip);

        var exceptionParts = new List<string>();

        if (unvalidatedOvertimeCount > 0)
            exceptionParts.Add($"{employee.Name.FirstName} {employee.Name.LastName} has {unvalidatedOvertimeCount} unvalidated overtime request(s) this period.");

        return new EmployeeCalculationResult(true, exceptionParts.Count > 0 ? string.Join(" ", exceptionParts) : null);
    }
}
