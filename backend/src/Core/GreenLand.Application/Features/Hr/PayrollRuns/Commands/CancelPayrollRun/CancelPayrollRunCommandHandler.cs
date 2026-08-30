using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Payslips.Specifications;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.CancelPayrollRun;

public sealed class CancelPayrollRunCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CancelPayrollRunCommand, Result>
{
    public async Task<Result> Handle(CancelPayrollRunCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollRun>();
        var run = await repository.GetByIdAsync(request.PayrollRunId, cancellationToken);

        if (run is null)
            return Result.Failure(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.PayrollRunId}' was not found."));

        if (run.Status is PayrollRunStatus.Finalized or PayrollRunStatus.Locked or PayrollRunStatus.BankPaymentGenerated
            or PayrollRunStatus.Posted or PayrollRunStatus.Cancelled or PayrollRunStatus.Reversed or PayrollRunStatus.Rejected)
        {
            return Result.Failure(Error.Conflict("PayrollRun.CannotCancel", "A finalized, locked, paid, rejected, or already-closed run cannot be cancelled."));
        }

        run.Cancel(request.Reason);
        repository.Update(run);

        // A cancelled run's payslips previously stayed Calculated/Locked with real computed figures --
        // still returned by every payslip query as if the run that produced them were still good. Void
        // each one so the cancellation is actually reflected in the data it produced, not just the run row.
        var payslipRepository = unitOfWork.Repository<Payslip>();
        var payslips = await payslipRepository.ListAsync(new PayslipsByRunSpec(run.Id), cancellationToken);

        // Only the ones still standing: Payslip.Void refuses an already voided or reversed slip, and a
        // run can reach cancellation with either of those in it (a payslip can be voided on its own).
        // Voiding the whole list unfiltered would throw and fail the cancellation outright.
        foreach (var payslip in payslips.Where(p => p.Status is PayslipStatus.Calculated or PayslipStatus.Locked))
        {
            payslip.Void($"Payroll run '{run.PayrollRunNumber}' was cancelled.");
            payslipRepository.Update(payslip);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
