using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.PayrollRuns.Commands.ApprovePayrollRun;

public sealed class ApprovePayrollRunCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<ApprovePayrollRunCommand, Result>
{
    public async Task<Result> Handle(ApprovePayrollRunCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<PayrollRun>();
        var run = await repository.GetByIdAsync(request.PayrollRunId, cancellationToken);

        if (run is null)
            return Result.Failure(Error.NotFound("PayrollRun.NotFound", $"Payroll run '{request.PayrollRunId}' was not found."));

        if (run.Status != PayrollRunStatus.PendingApproval || run.CurrentApprovalStage is null)
            return Result.Failure(Error.Conflict("PayrollRun.NotPendingApproval", "This run is not awaiting approval."));

        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is null)
            return Result.Failure(Error.Validation("PayrollRun.InvalidApprover", "The specified approver does not exist."));

        var stage = run.CurrentApprovalStage.Value;
        var now = dateTimeProvider.UtcNow;

        run.AdvanceApproval(now);
        repository.Update(run);

        var approval = PayrollRunApproval.Create(run.Id, stage, request.ApproverId, ApprovalDecision.Approved, request.Comments, now);
        await unitOfWork.Repository<PayrollRunApproval>().AddAsync(approval, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
