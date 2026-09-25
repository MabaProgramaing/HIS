using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveBalances;
using GreenLand.Application.Features.Hr.LoansAndAdvances;
using GreenLand.Application.Features.Hr.Offboarding.DTOs;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.Offboarding.Commands.CalculateFinalSettlement;

public sealed class CalculateFinalSettlementCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext)
    : IRequestHandler<CalculateFinalSettlementCommand, Result<FinalSettlementResultDto>>
{
    public async Task<Result<FinalSettlementResultDto>> Handle(CalculateFinalSettlementCommand request, CancellationToken cancellationToken)
    {
        var caseRepository = unitOfWork.Repository<OffboardingCase>();
        var offboardingCase = await caseRepository.GetByIdAsync(request.CaseId, cancellationToken);

        if (offboardingCase is null)
            return Result.Failure<FinalSettlementResultDto>(Error.NotFound("OffboardingCase.NotFound", $"Offboarding case '{request.CaseId}' was not found."));

        if (offboardingCase.Status != OffboardingCaseStatus.ClearanceComplete)
        {
            return Result.Failure<FinalSettlementResultDto>(Error.Conflict(
                "OffboardingCase.ClearanceNotComplete", "Only a case with clearance complete can have its final settlement calculated."));
        }

        var employee = await unitOfWork.Repository<Employee>().GetByIdAsync(offboardingCase.EmployeeId, cancellationToken);

        if (employee is null)
            return Result.Failure<FinalSettlementResultDto>(Error.NotFound("Employee.NotFound", $"Employee '{offboardingCase.EmployeeId}' was not found."));

        // Bounded by the same date as FinalSettlementCalculator (HIS-233), and this one is not optional.
        // The calculator now refuses a contract that had lapsed by the last working day; if this GATE still
        // accepted one, the command would pass its own check and then settle against a baseSalary of 0 --
        // reporting success for a settlement of nothing. A gate and the calculation behind it have to ask the
        // same question.
        var hasActiveContractWithSalary = await dbContext.EmploymentContracts.AsNoTracking()
            .AnyAsync(c => c.EmployeeId == employee.Id && c.Status == ContractStatus.Active && c.BaseSalary != null
                && c.StartDate <= offboardingCase.LastWorkingDate
                && (c.EndDate == null || c.EndDate >= offboardingCase.LastWorkingDate), cancellationToken);

        if (!hasActiveContractWithSalary)
        {
            return Result.Failure<FinalSettlementResultDto>(Error.Validation(
                "OffboardingCase.NoActiveSalariedContract", "This employee has no active contract with a base salary to settle against."));
        }

        var result = await FinalSettlementCalculator.ComputeAsync(dbContext, employee, offboardingCase.LastWorkingDate, cancellationToken);

        var position = await unitOfWork.Repository<Position>().GetByIdAsync(employee.CurrentPositionId, cancellationToken);
        var facilityId = position?.FacilityId;

        // Spec §17/§48.1 "Currency and pay frequency": same resolution PayrollCalculationRunner uses for an
        // ordinary payslip -- the active contract's own override wins, falling back to the facility default.
        // Date-bounded with the other two (HIS-233): this must resolve the currency of the SAME contract the
        // settlement is computed from, or a lapsed contract in another currency would relabel the amount.
        var activeContractCurrency = await dbContext.EmploymentContracts.AsNoTracking()
            .Where(c => c.EmployeeId == employee.Id && c.Status == ContractStatus.Active
                && c.StartDate <= offboardingCase.LastWorkingDate
                && (c.EndDate == null || c.EndDate >= offboardingCase.LastWorkingDate))
            .OrderByDescending(c => c.StartDate)
            .Select(c => c.Currency)
            .FirstOrDefaultAsync(cancellationToken);
        var facilityCurrency = facilityId is null
            ? null
            : await dbContext.Facilities.AsNoTracking().Where(f => f.Id == facilityId).Select(f => f.Currency).FirstOrDefaultAsync(cancellationToken);
        var currency = activeContractCurrency ?? facilityCurrency;

        var periodStart = result.PaidThroughDate.AddDays(1);

        if (periodStart > offboardingCase.LastWorkingDate)
            periodStart = offboardingCase.LastWorkingDate;

        var run = PayrollRun.Create(
            $"FS-{offboardingCase.Id:N}", facilityId, PayrollRunType.FinalSettlement, periodStart, offboardingCase.LastWorkingDate, adjustsPayrollRunId: null);

        await unitOfWork.Repository<PayrollRun>().AddAsync(run, cancellationToken);

        // Committed immediately: every child row below (Payslip, then PayslipLine) references an id
        // (PayrollRunId, then PayslipId) via a plain scalar FK with no navigation property, so EF Core's
        // change tracker has no relationship fixup to order these inserts within a single SaveChanges batch
        // -- without saving each parent first, Postgres rejects the child insert with a foreign-key
        // violation (caught by a real HTTP walkthrough, not the unit tests, which use an in-memory provider
        // that does not enforce this constraint the same way).
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var payslip = Payslip.Create(run.Id, employee.Id, employee.CurrentPositionId, result.BaseSalary, currency);
        await unitOfWork.Repository<Payslip>().AddAsync(payslip, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var lineRepository = unitOfWork.Repository<PayslipLine>();

        await lineRepository.AddAsync(
            PayslipLine.Create(payslip.Id, null, "OUTSTANDING_SALARY", "Outstanding Salary", PayrollComponentType.Earning, result.OutstandingSalary),
            cancellationToken);

        foreach (var leaveLine in result.LeaveEncashmentLines)
        {
            await lineRepository.AddAsync(
                PayslipLine.Create(payslip.Id, null, "LEAVE_ENCASH", $"Leave Encashment - {leaveLine.LeaveTypeName}", PayrollComponentType.Earning, leaveLine.Amount),
                cancellationToken);

            var (balance, isNew) = await LeaveLedgerPoster.GetOrCreateBalanceAsync(
                unitOfWork, employee.Id, leaveLine.LeaveTypeId, offboardingCase.LastWorkingDate.Year, cancellationToken);

            await LeaveLedgerPoster.PostAsync(
                unitOfWork, balance, isNew, LeaveLedgerEntryType.Encashment, leaveLine.Days, offboardingCase.LastWorkingDate,
                "OffboardingCase", offboardingCase.Id, $"Final settlement encashment via offboarding case {offboardingCase.Id}.", cancellationToken);
        }

        if (result.Overtime > 0)
        {
            await lineRepository.AddAsync(
                PayslipLine.Create(payslip.Id, null, "OT_FINAL", "Unpaid Overtime (Final Settlement)", PayrollComponentType.Earning, result.Overtime),
                cancellationToken);
        }

        if (result.EndOfServiceBenefit > 0)
        {
            await lineRepository.AddAsync(
                PayslipLine.Create(payslip.Id, null, "EOS_BENEFIT", "End-of-Service Benefit", PayrollComponentType.Earning, result.EndOfServiceBenefit),
                cancellationToken);
        }

        var loanRepository = unitOfWork.Repository<EmployeeLoan>();

        var activeLoanIds = await dbContext.EmployeeLoans.AsNoTracking()
            .Where(l => l.EmployeeId == employee.Id && l.Status == LoanStatus.Active && l.Balance > 0)
            .Select(l => new { l.Id, l.LoanType })
            .ToListAsync(cancellationToken);

        foreach (var loanSummary in activeLoanIds)
        {
            var loan = await loanRepository.GetByIdAsync(loanSummary.Id, cancellationToken);

            if (loan is null || loan.Status != LoanStatus.Active || loan.Balance <= 0)
                continue;

            var appliedAmount = loan.ApplyInstallment(loan.Balance);
            loanRepository.Update(loan);

            await LoanLedgerPoster.PostAsync(
                unitOfWork, loan, LoanLedgerEntryType.Repayment, appliedAmount, offboardingCase.LastWorkingDate,
                "OffboardingCase", offboardingCase.Id, "Final settlement payoff.", cancellationToken);

            await lineRepository.AddAsync(
                PayslipLine.Create(payslip.Id, null, "LOAN", $"Loan Payoff ({loanSummary.LoanType}) - {loanSummary.Id:N}", PayrollComponentType.Deduction, appliedAmount),
                cancellationToken);
        }

        var gross = result.OutstandingSalary + result.LeaveEncashment + result.Overtime + result.EndOfServiceBenefit;
        var deductions = result.Loans;

        payslip.Recalculate(gross, deductions, 0);

        run.StartDataCollection();
        run.Calculate(hasExceptions: false, exceptionSummary: null);
        unitOfWork.Repository<PayrollRun>().Update(run);

        // Saves the lines/loan updates/run-status transitions accumulated above before the case update
        // below -- run.Id was already committed by the very first SaveChanges call, so this split is not
        // load-bearing for the foreign key the same way the earlier ones are; kept for the same
        // one-logical-step-per-save clarity as the rest of this handler.
        await unitOfWork.SaveChangesAsync(cancellationToken);

        offboardingCase.ApproveFinalSettlement(run.Id);
        caseRepository.Update(offboardingCase);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(result);
    }
}
