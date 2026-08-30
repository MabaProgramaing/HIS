using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.LeaveBalances;
using GreenLand.Application.Features.Hr.LoansAndAdvances;
using GreenLand.Application.Features.Hr.Payslips.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.ReversePayrollRun;

/// <summary>
/// Spec §48 financial-controls gap-analysis finding: reversing a payroll run used to negate every payslip
/// line without re-deriving the domain-specific side effects those lines represented, leaving a reversed
/// run's loan repayments and late-arrival leave deductions silently still applied. Now credits both back:
/// every <see cref="LoanLedgerEntry"/> and <see cref="LeaveLedgerEntry"/> this specific run posted (found by
/// <c>ReferenceType</c>/<c>ReferenceId</c> -- the exact same fields <c>PayrollCalculationRunner</c> stamped
/// them with) gets a compensating entry referencing the new reversal run.
/// </summary>
public sealed class ReversePayrollRunCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReversePayrollRunCommand, Result<Guid>>
{
    private const string LateArrivalReferenceType = "PayrollRun-LateArrival";
    public async Task<Result<Guid>> Handle(ReversePayrollRunCommand request, CancellationToken cancellationToken)
    {
        var runRepository = unitOfWork.Repository<PayrollRun>();
        var originalRun = await runRepository.GetByIdAsync(request.PayrollRunId, cancellationToken);

        if (originalRun is null)
            return Result.Failure<Guid>(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.PayrollRunId}' was not found."));

        if (originalRun.Status is not (PayrollRunStatus.Locked or PayrollRunStatus.BankPaymentGenerated or PayrollRunStatus.Posted))
            return Result.Failure<Guid>(Error.Conflict("PayrollRun.CannotReverse", "Only a locked, paid, or posted run can be reversed."));

        var numberTaken = await dbContext.PayrollRuns.AsNoTracking()
            .AnyAsync(r => r.PayrollRunNumber == request.ReversalRunNumber.Trim().ToUpper(), cancellationToken);

        if (numberTaken)
            return Result.Failure<Guid>(Error.Conflict("PayrollRun.NumberTaken", $"Payroll run number '{request.ReversalRunNumber}' is already in use."));

        var now = dateTimeProvider.UtcNow;

        originalRun.Reverse(request.Reason);
        runRepository.Update(originalRun);

        var reversalRun = PayrollRun.CreateReversal(
            request.ReversalRunNumber, originalRun.FacilityId, originalRun.RunType, originalRun.PayPeriodStart, originalRun.PayPeriodEnd, originalRun.Id, now);

        await runRepository.AddAsync(reversalRun, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var originalPayslips = await unitOfWork.Repository<Payslip>().ListAsync(new PayslipsByRunSpec(originalRun.Id), cancellationToken);
        var payslipRepository = unitOfWork.Repository<Payslip>();
        var lineRepository = unitOfWork.Repository<PayslipLine>();

        foreach (var originalPayslip in originalPayslips)
        {
            if (originalPayslip.Status != PayslipStatus.Locked)
                continue;

            var reversalPayslip = Payslip.Create(reversalRun.Id, originalPayslip.EmployeeId, originalPayslip.PositionId, originalPayslip.BaseSalarySnapshot, originalPayslip.Currency);
            await payslipRepository.AddAsync(reversalPayslip, cancellationToken);

            var originalLines = await lineRepository.ListAsync(new PayslipLinesByPayslipSpec(originalPayslip.Id), cancellationToken);

            foreach (var originalLine in originalLines)
            {
                var reversalLine = PayslipLine.Create(
                    reversalPayslip.Id, originalLine.PayrollComponentId, originalLine.ComponentCodeSnapshot, originalLine.ComponentNameSnapshot,
                    originalLine.ComponentType, -originalLine.Amount);
                await lineRepository.AddAsync(reversalLine, cancellationToken);
            }

            reversalPayslip.Recalculate(-originalPayslip.GrossEarnings, -originalPayslip.TotalDeductions, -originalPayslip.TotalEmployerContributions);
            reversalPayslip.Lock(-originalPayslip.YtdGrossEarnings, -originalPayslip.YtdTotalDeductions, -originalPayslip.YtdNetPay);
        }

        // Credit back every loan repayment this specific run posted -- the payslip-line negation above
        // never touched EmployeeLoan.Balance, so without this the employee's loan stays short-repaid even
        // after the payroll that repaid it is reversed.
        var loanRepaymentEntries = await dbContext.LoanLedgerEntries.AsNoTracking()
            .Where(e => e.ReferenceType == "PayrollRun" && e.ReferenceId == originalRun.Id && e.EntryType == LoanLedgerEntryType.Repayment)
            .ToListAsync(cancellationToken);

        var loanRepository = unitOfWork.Repository<EmployeeLoan>();

        foreach (var repaymentEntry in loanRepaymentEntries)
        {
            var loan = await loanRepository.GetByIdAsync(repaymentEntry.LoanId, cancellationToken);

            if (loan is null)
                continue;

            loan.ReverseInstallment(repaymentEntry.Amount);
            loanRepository.Update(loan);

            await LoanLedgerPoster.PostAsync(
                unitOfWork, loan, LoanLedgerEntryType.Reversal, repaymentEntry.Amount, DateOnly.FromDateTime(now.UtcDateTime),
                "PayrollRun", reversalRun.Id, $"Reversal of the installment posted by payroll run '{originalRun.PayrollRunNumber}'.", cancellationToken);
        }

        // Credit back every late-arrival leave deduction this specific run posted -- see
        // PayrollCalculationRunner's own late-arrival block for how the original negative Adjustment was posted.
        var lateArrivalEntries = await dbContext.LeaveLedgerEntries.AsNoTracking()
            .Where(e => e.ReferenceType == LateArrivalReferenceType && e.ReferenceId == originalRun.Id && e.EntryType == LeaveLedgerEntryType.Adjustment)
            .ToListAsync(cancellationToken);

        foreach (var deductionEntry in lateArrivalEntries)
        {
            var (leaveBalance, leaveBalanceIsNew) = await LeaveLedgerPoster.GetOrCreateBalanceAsync(
                unitOfWork, deductionEntry.EmployeeId, deductionEntry.LeaveTypeId, deductionEntry.PolicyYear, cancellationToken);

            await LeaveLedgerPoster.PostAsync(
                unitOfWork, leaveBalance, leaveBalanceIsNew, LeaveLedgerEntryType.Adjustment, -deductionEntry.Amount, DateOnly.FromDateTime(now.UtcDateTime),
                LateArrivalReferenceType, reversalRun.Id, $"Reversal of the late-arrival deduction posted by payroll run '{originalRun.PayrollRunNumber}'.",
                cancellationToken);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(reversalRun.Id);
    }
}
