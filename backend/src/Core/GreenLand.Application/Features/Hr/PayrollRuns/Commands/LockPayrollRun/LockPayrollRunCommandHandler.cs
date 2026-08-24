using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Payslips.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.LockPayrollRun;

public sealed class LockPayrollRunCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<LockPayrollRunCommand, Result>
{
    public async Task<Result> Handle(LockPayrollRunCommand request, CancellationToken cancellationToken)
    {
        var runRepository = unitOfWork.Repository<PayrollRun>();
        var run = await runRepository.GetByIdAsync(request.PayrollRunId, cancellationToken);

        if (run is null)
            return Result.Failure(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.PayrollRunId}' was not found."));

        if (run.Status != PayrollRunStatus.Finalized)
            return Result.Failure(Error.Conflict("PayrollRun.NotFinalized", "Only a finalized run can be locked."));

        var now = dateTimeProvider.UtcNow;
        var policyYear = run.PayPeriodEnd.Year;

        var payslipRepository = unitOfWork.Repository<Payslip>();
        var payslips = await payslipRepository.ListAsync(new PayslipsByRunSpec(run.Id), cancellationToken);

        foreach (var payslip in payslips)
        {
            if (payslip.Status != PayslipStatus.Calculated)
                continue;

            var priorLockedTotals = await (
                from p in dbContext.Payslips.AsNoTracking()
                join r in dbContext.PayrollRuns.AsNoTracking() on p.PayrollRunId equals r.Id
                where p.EmployeeId == payslip.EmployeeId && p.Id != payslip.Id
                    && (p.Status == PayslipStatus.Locked) && r.PayPeriodEnd.Year == policyYear
                select new { p.GrossEarnings, p.TotalDeductions, p.NetPay })
                .ToListAsync(cancellationToken);

            var ytdGross = priorLockedTotals.Sum(x => x.GrossEarnings) + payslip.GrossEarnings;
            var ytdDeductions = priorLockedTotals.Sum(x => x.TotalDeductions) + payslip.TotalDeductions;
            var ytdNet = priorLockedTotals.Sum(x => x.NetPay) + payslip.NetPay;

            payslip.Lock(ytdGross, ytdDeductions, ytdNet);
            payslipRepository.Update(payslip);
        }

        run.Lock(now);
        runRepository.Update(run);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
