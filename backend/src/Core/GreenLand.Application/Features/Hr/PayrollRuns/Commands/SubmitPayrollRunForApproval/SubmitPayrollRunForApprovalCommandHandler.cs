using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.SubmitPayrollRunForApproval;

public sealed class SubmitPayrollRunForApprovalCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SubmitPayrollRunForApprovalCommand, Result>
{
    public async Task<Result> Handle(SubmitPayrollRunForApprovalCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollRun>();
        var run = await repository.GetByIdAsync(request.PayrollRunId, cancellationToken);

        if (run is null)
            return Result.Failure(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.PayrollRunId}' was not found."));

        if (run.Status != PayrollRunStatus.ExceptionReview)
            return Result.Failure(Error.Conflict("PayrollRun.NotReadyForApproval", "Only a run that has completed exception review can be submitted for approval."));

        run.SubmitForApproval();
        repository.Update(run);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
