using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Payslips.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.ReversePayrollRun;

public sealed class ReversePayrollRunCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ReversePayrollRunCommand, Result<Guid>>
{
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

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(reversalRun.Id);
    }
}
